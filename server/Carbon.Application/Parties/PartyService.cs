// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.World;
using Carbon.Contracts.Social;
using Carbon.Progression.Rewards;

namespace Carbon.Application.Parties;

/// <summary>
/// Parties (ADR-101): invites, leadership, held seats and the member vitals. Parties live in memory only and span every
/// world. A character is keyed to at most one party, so a relog returns to the same seat. One gate guards the state; it
/// is never held while a world lock is taken, so the world tick may read the roster under its own lock.
/// </summary>
public sealed partial class PartyService : IPartyService, IPartyRoster, IPlayerPresenceObserver
{
    private readonly System.Threading.Lock _gate = new();
    private readonly PartyRules _rules;
    private readonly IPartyOutboundSink _sink;
    private readonly ISystemNoticeService _notices;
    private readonly IChatBlockList? _blocks;
    private readonly TimeProvider _time;
    private readonly Dictionary<ulong, (Guid Id, string Name)> _online = [];
    private readonly Dictionary<string, ulong> _byName = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<Guid, Party> _partyOf = [];
    private readonly List<Party> _parties = [];
    private long _lastPartyId;
    private readonly Dictionary<long, Guid> _lapses = []; // Parties that ended because a held seat ran out, and whose.
    private readonly Dictionary<(Guid Inviter, Guid Invitee), DateTimeOffset> _invites = [];

    /// <summary>Initializes a new instance of the <see cref="PartyService"/> class.</summary>
    public PartyService(
        PartyRules rules,
        IPartyOutboundSink sink,
        ISystemNoticeService notices,
        IChatBlockList? blocks = null,
        TimeProvider? time = null)
    {
        _rules = rules ?? throw new ArgumentNullException(nameof(rules));
        _sink = sink ?? throw new ArgumentNullException(nameof(sink));
        _notices = notices ?? throw new ArgumentNullException(nameof(notices));
        _blocks = blocks;
        _time = time ?? TimeProvider.System;
    }

    /// <summary>Gets the number of parties.</summary>
    internal int Count
    {
        get
        {
            lock (_gate)
            {
                return _parties.Count;
            }
        }
    }

    /// <inheritdoc/>
    public void Command(ulong connectionId, PartyAction action, string? targetName)
    {
        string target = (targetName ?? string.Empty).Trim();
        if (target.Length > SocialLimits.MaxPartyTargetLength)
        {
            return;
        }

        lock (_gate)
        {
            if (!_online.TryGetValue(connectionId, out (Guid Id, string Name) me))
            {
                return;
            }

            if (action == PartyAction.Invite)
            {
                this.InviteLocked(connectionId, me.Id, me.Name, target);
                return;
            }

            if (!_partyOf.TryGetValue(me.Id, out Party? party))
            {
                this.RefuseLocked(connectionId, string.Empty, PartyRefusal.NoParty);
                return;
            }

            if (action == PartyAction.Leave)
            {
                this.RemoveLocked(party, party.IndexOf(me.Id), SystemNoticeKind.PartyLeft);
                return;
            }

            if (party.LeaderId != me.Id)
            {
                this.RefuseLocked(connectionId, string.Empty, PartyRefusal.NotLeader);
                return;
            }

            if (action == PartyAction.Disband)
            {
                this.DisbandLocked(party);
                return;
            }

            int index = party.Seats.FindIndex(seat => string.Equals(seat.Name, target, StringComparison.OrdinalIgnoreCase));
            if (index < 0 || party.Seats[index].CharacterId == me.Id)
            {
                this.RefuseLocked(connectionId, target, index < 0 ? PartyRefusal.NotMember : PartyRefusal.Self);
            }
            else if (action == PartyAction.Kick)
            {
                this.RemoveLocked(party, index, SystemNoticeKind.PartyKicked);
            }
            else if (action == PartyAction.Promote)
            {
                party.LeaderId = party.Seats[index].CharacterId;
                this.NotifyLocked(party, SystemNoticeKind.PartyLeaderChanged, party.Seats[index].Name);
                this.PublishLocked(party);
            }
        }
    }

    /// <inheritdoc/>
    public bool TryCollectPartyRecipients(ulong connectionId, List<ulong> output)
    {
        ArgumentNullException.ThrowIfNull(output);
        lock (_gate)
        {
            if (!_online.TryGetValue(connectionId, out (Guid Id, string Name) me) || !_partyOf.TryGetValue(me.Id, out Party? party))
            {
                return false;
            }

            foreach (PartySeat seat in party.Seats)
            {
                if (seat.ConnectionId != 0UL)
                {
                    output.Add(seat.ConnectionId);
                }
            }

            return true;
        }
    }

    /// <inheritdoc/>
    public int CopyMembers(Guid characterId, Span<PartyMemberRef> members)
    {
        lock (_gate)
        {
            if (!_partyOf.TryGetValue(characterId, out Party? party))
            {
                return 0;
            }

            for (int i = 0; i < party.Seats.Count; i++)
            {
                members[i] = new PartyMemberRef(party.Seats[i].CharacterId, party.Seats[i].ConnectionId);
            }

            return party.Seats.Count;
        }
    }

    /// <summary>Gets the leader of the party a character is in.</summary>
    public bool TryGetLeader(Guid characterId, out Guid leaderId)
    {
        lock (_gate)
        {
            bool found = _partyOf.TryGetValue(characterId, out Party? party);
            leaderId = found ? party!.LeaderId : Guid.Empty;
            return found;
        }
    }

    /// <summary>Gets the id of the party a character is in.</summary>
    public bool TryGetPartyId(Guid characterId, out long partyId)
    {
        lock (_gate)
        {
            bool found = _partyOf.TryGetValue(characterId, out Party? party);
            partyId = found ? party!.Id : 0L;
            return found;
        }
    }

    /// <inheritdoc/>
    public bool TryGetLapse(long partyId, out Guid characterId)
    {
        lock (_gate)
        {
            return _lapses.TryGetValue(partyId, out characterId);
        }
    }

    /// <inheritdoc/>
    public bool Exists(long partyId)
    {
        lock (_gate)
        {
            for (int i = 0; i < _parties.Count; i++)
            {
                if (_parties[i].Id == partyId)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <inheritdoc/>
    public int TakeLootTurn(Guid characterId)
    {
        lock (_gate)
        {
            if (!_partyOf.TryGetValue(characterId, out Party? party))
            {
                return 0;
            }

            int turn = party.LootTurn;
            party.LootTurn = turn == int.MaxValue ? 0 : turn + 1;
            return turn;
        }
    }

    /// <inheritdoc/>
    public void OnPlayerEntered(ulong connectionId, Guid characterId, string characterName, ulong networkId, ulong power = 100UL, byte classId = 255)
    {
        lock (_gate)
        {
            if (_online.TryGetValue(connectionId, out (Guid Id, string Name) known))
            {
                if (known.Id == characterId)
                {
                    return; // A zone change.
                }

                this.LeftLocked(connectionId);
            }

            _online[connectionId] = (characterId, characterName);
            _byName[characterName] = connectionId;
            if (_partyOf.TryGetValue(characterId, out Party? party))
            {
                PartySeat seat = party.Seats[party.IndexOf(characterId)];
                if (seat.ConnectionId == 0UL && _time.GetUtcNow() >= seat.HeldUntil)
                {
                    this.RemoveLocked(party, party.IndexOf(characterId), SystemNoticeKind.PartyLeft);
                }
                else
                {
                    seat.ConnectionId = connectionId;
                    seat.Name = characterName;
                    this.PublishLocked(party);
                    return;
                }
            }

            _sink.SendPartyStatus(connectionId, new PartyStatusView([], [], 0, 0));
        }
    }

    /// <inheritdoc/>
    public void OnPlayerLevelChanged(ulong connectionId, Guid characterId, ulong power)
    {
        // The vitals carry the power.
    }

    /// <inheritdoc/>
    public void OnPlayerLeft(ulong connectionId)
    {
        lock (_gate)
        {
            this.LeftLocked(connectionId);
        }
    }

    private void LeftLocked(ulong connectionId)
    {
        if (!_online.Remove(connectionId, out (Guid Id, string Name) me))
        {
            return;
        }

        if (_byName.TryGetValue(me.Name, out ulong current) && current == connectionId)
        {
            _ = _byName.Remove(me.Name);
        }

        if (_partyOf.TryGetValue(me.Id, out Party? party))
        {
            PartySeat seat = party.Seats[party.IndexOf(me.Id)];
            if (seat.ConnectionId != connectionId)
            {
                return; // A newer connection already holds the seat.
            }

            seat.ConnectionId = 0UL;
            seat.HeldUntil = _time.GetUtcNow() + TimeSpan.FromSeconds(_rules.SeatHoldSeconds);
            this.PublishLocked(party);
        }
    }

    private void InviteLocked(ulong connectionId, Guid inviterId, string inviterName, string targetName)
    {
        if (!_byName.TryGetValue(targetName, out ulong targetConnection) || !_online.TryGetValue(targetConnection, out (Guid Id, string Name) target))
        {
            _notices.Notify(connectionId, SystemNoticeKind.PlayerNotFound, targetName);
            return;
        }

        // What is wrong on the inviter's side comes first, so the answer about the other player never depends on a block.
        string? refusal = target.Id == inviterId ? PartyRefusal.Self
            : this.SeatRefusalLocked(inviterId) ??
              (_partyOf.ContainsKey(target.Id) || this.BlockedEitherWay(connectionId, inviterName, targetConnection, target.Name) ? PartyRefusal.Unavailable : null);
        if (refusal is not null)
        {
            this.RefuseLocked(connectionId, target.Name, refusal);
            return;
        }

        DateTimeOffset now = _time.GetUtcNow();
        if (_invites.TryGetValue((inviterId, target.Id), out DateTimeOffset pending) && pending > now)
        {
            return;
        }

        // Ignored invites are never answered; drop the expired ones here, off the tick.
        foreach (((Guid, Guid) key, DateTimeOffset expires) in _invites)
        {
            if (expires <= now)
            {
                _ = _invites.Remove(key);
            }
        }

        _invites[(inviterId, target.Id)] = now + TimeSpan.FromSeconds(_rules.InviteLifetimeSeconds);
        Guid inviteeId = target.Id;
        _ = _notices.Offer(
            targetConnection,
            SystemNoticeKind.PartyInvite,
            TimeSpan.FromSeconds(_rules.InviteLifetimeSeconds),
            accept => this.Answer(inviterId, inviteeId, accept),
            inviterName);
    }

    private void Answer(Guid inviterId, Guid inviteeId, bool accept)
    {
        lock (_gate)
        {
            if (!_invites.Remove((inviterId, inviteeId), out DateTimeOffset until) || _time.GetUtcNow() >= until ||
                !this.TryFindOnlineLocked(inviterId, out ulong inviter, out string inviterName) ||
                !this.TryFindOnlineLocked(inviteeId, out ulong invitee, out string inviteeName))
            {
                return;
            }

            if (!accept)
            {
                _notices.Notify(inviter, SystemNoticeKind.PartyDeclined, inviteeName);
                return;
            }

            string? refusal = this.SeatRefusalLocked(inviterId) == PartyRefusal.Full ? PartyRefusal.Full
                : this.BlockedEitherWay(inviter, inviterName, invitee, inviteeName) || !this.CanJoinLocked(inviterId, inviteeId) ? PartyRefusal.Unavailable
                : null;
            if (refusal is not null)
            {
                this.RefuseLocked(invitee, inviterName, refusal);
                return;
            }

            if (!_partyOf.TryGetValue(inviterId, out Party? party))
            {
                party = new Party { Id = ++_lastPartyId, LeaderId = inviterId };
                party.Seats.Add(new PartySeat { CharacterId = inviterId, Name = inviterName, ConnectionId = inviter });
                _partyOf[inviterId] = party;
                _parties.Add(party);
            }

            party.Seats.Add(new PartySeat { CharacterId = inviteeId, Name = inviteeName, ConnectionId = invitee });
            _partyOf[inviteeId] = party;
            this.NotifyLocked(party, SystemNoticeKind.PartyJoined, inviteeName);
            this.PublishLocked(party);
        }
    }

    /// <summary>The invitee is in no party, and the inviter is in none or leads one with a free seat.</summary>
    private bool CanJoinLocked(Guid inviterId, Guid inviteeId) =>
        !_partyOf.ContainsKey(inviteeId) && this.SeatRefusalLocked(inviterId) is null;

    /// <summary>Why the inviter cannot seat anybody, or <see langword="null"/> when they can.</summary>
    private string? SeatRefusalLocked(Guid inviterId) =>
        !_partyOf.TryGetValue(inviterId, out Party? party) ? null
        : party.LeaderId != inviterId ? PartyRefusal.NotLeader
        : party.Seats.Count >= PartyRewardSplit.MaxMembers ? PartyRefusal.Full
        : null;

    private bool BlockedEitherWay(ulong first, string firstName, ulong second, string secondName) =>
        _blocks is not null && (_blocks.IsBlocking(first, secondName) || _blocks.IsBlocking(second, firstName));

    private bool TryFindOnlineLocked(Guid characterId, out ulong connectionId, out string name)
    {
        foreach (KeyValuePair<ulong, (Guid Id, string Name)> entry in _online)
        {
            if (entry.Value.Id == characterId)
            {
                connectionId = entry.Key;
                name = entry.Value.Name;
                return true;
            }
        }

        connectionId = 0UL;
        name = string.Empty;
        return false;
    }

    private void RemoveLocked(Party party, int index, SystemNoticeKind kind)
    {
        PartySeat gone = party.Seats[index];
        this.NotifyLocked(party, kind, gone.Name);
        party.Seats.RemoveAt(index);
        _ = _partyOf.Remove(gone.CharacterId);
        if (gone.ConnectionId != 0UL)
        {
            _sink.SendPartyStatus(gone.ConnectionId, new PartyStatusView([], [], 0, 0));
        }

        if (party.Seats.Count < 2)
        {
            this.DisbandLocked(party);
            return;
        }

        if (party.LeaderId == gone.CharacterId)
        {
            party.LeaderId = party.Seats[0].CharacterId; // The earliest to join.
            this.NotifyLocked(party, SystemNoticeKind.PartyLeaderChanged, party.Seats[0].Name);
        }

        this.PublishLocked(party);
    }

    private void DisbandLocked(Party party)
    {
        this.NotifyLocked(party, SystemNoticeKind.PartyDisbanded, null);
        foreach (PartySeat seat in party.Seats)
        {
            _ = _partyOf.Remove(seat.CharacterId);
            if (seat.ConnectionId != 0UL)
            {
                _sink.SendPartyStatus(seat.ConnectionId, new PartyStatusView([], [], 0, 0));
            }
        }

        party.Seats.Clear();
        _ = _parties.Remove(party);
    }

    private void PublishLocked(Party party)
    {
        int count = party.Seats.Count;
        string[] names = new string[count];
        bool[] online = new bool[count];
        for (int i = 0; i < count; i++)
        {
            names[i] = party.Seats[i].Name;
            online[i] = party.Seats[i].ConnectionId != 0UL;
            party.Seats[i].LastSent = default; // The client's slots moved: send every member's vitals again.
        }

        byte leader = (byte)Math.Max(0, party.IndexOf(party.LeaderId));
        for (int i = 0; i < count; i++)
        {
            if (party.Seats[i].ConnectionId != 0UL)
            {
                _sink.SendPartyStatus(party.Seats[i].ConnectionId, new PartyStatusView(names, online, leader, (byte)i));
            }
        }
    }

    private void NotifyLocked(Party party, SystemNoticeKind kind, string? name)
    {
        foreach (PartySeat seat in party.Seats)
        {
            if (seat.ConnectionId != 0UL)
            {
                _notices.Notify(seat.ConnectionId, kind, name is null ? [] : [name]);
            }
        }
    }

    private void RefuseLocked(ulong connectionId, string name, string reason) =>
        _notices.Notify(connectionId, SystemNoticeKind.PartyRefused, name, reason);
}
