// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Sinks;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.Persistence;
using Carbon.Application.Parties;
using Carbon.Application.World.Hosting;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Contracts.Social;
using Carbon.Economy.Rift;
using Carbon.Items.Rift;
using Carbon.Maps.Rift;
using Carbon.Progression.Rewards;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.Rift;

/// <summary>
/// Rift offers (ADR-106 D1, D5): opened by a party leader at the Rift Keeper of Skyhaven, agreed by two to four members
/// who are all in Skyhaven, then run in the rift world. Offers live in memory, under their own lock; no world is called
/// while it is held, so it is never held together with a world's lock.
/// </summary>
internal sealed class RiftOfferService
{
    private readonly Lock _riftGate = new();
    private readonly List<RiftOffer> _riftOffers = [];
    private readonly HashSet<long> _riftStarting = [];
    private readonly IWorldJourneys _journeys;
    private readonly RiftAdmission _rift;
    private readonly RiftKeeperDesk _hub;
    private readonly RiftLedger _ledger;
    private readonly RiftDraw _draw;
    private readonly IRiftOutboundSink _outbound;
    private readonly Func<ISystemNoticeService?> _notices;
    private readonly string _riftWorldId;
    private readonly string _hubWorldId;
    private readonly float _tileSize;
    private readonly ushort _tickRate;
    private readonly ShutdownDoors _doors;
    private readonly Late<PartyRoster> _parties;
    private readonly ILogger? _logger;
    private ulong _riftTicks;

    /// <summary>Initializes the offers of one rift world.</summary>
    /// <param name="journeys">Takes the party into the rift.</param>
    /// <param name="rift">The way into the runs of the rift world.</param>
    /// <param name="hub">Where offers are made: the Rift Keeper and the players of Skyhaven.</param>
    /// <param name="ledger">The rift world's progress and held pairs.</param>
    /// <param name="draw">What an offer is made from.</param>
    /// <param name="outbound">Where offer states go.</param>
    /// <param name="notices">The chat lines, attached after the worlds are built.</param>
    /// <param name="riftWorldId">The rift world.</param>
    /// <param name="hubWorldId">Skyhaven.</param>
    /// <param name="tileSize">Tile size of the rift world.</param>
    /// <param name="tickRate">Ticks a second.</param>
    /// <param name="doors">A stopping server takes no new offer.</param>
    /// <param name="parties">The party roster; without one nobody is offered a rift.</param>
    /// <param name="logger">The log.</param>
    public RiftOfferService(
        IWorldJourneys journeys,
        RiftAdmission rift,
        RiftKeeperDesk hub,
        RiftLedger ledger,
        RiftDraw draw,
        IRiftOutboundSink outbound,
        Func<ISystemNoticeService?> notices,
        string riftWorldId,
        string hubWorldId,
        float tileSize,
        ushort tickRate,
        ShutdownDoors doors,
        Late<PartyRoster> parties,
        ILogger? logger)
    {
        _journeys = journeys;
        _rift = rift;
        _hub = hub;
        _ledger = ledger;
        _draw = draw;
        _outbound = outbound;
        _notices = notices;
        _riftWorldId = riftWorldId;
        _hubWorldId = hubWorldId;
        _tileSize = tileSize;
        _tickRate = tickRate;
        _doors = doors;
        _parties = parties;
        _logger = logger;
    }

    // Without a roster nobody is offered a rift.
    private PartyRoster? Parties => _parties.OrNull;

    /// <summary>Answers one request of a player about rifts.</summary>
    public async ValueTask<RiftStatusSnapshot> SubmitAsync(ulong connectionId, RiftAction action, ulong npcNetworkId, byte tier)
    {
        if (_draw.Table is not { } table || this.Parties is null)
        {
            return RiftStatusSnapshot.Refused(OpStatus.NotFound, RiftError.Unavailable);
        }

        if (action == RiftAction.Leave)
        {
            return this.IsIn(connectionId, _riftWorldId) && _rift.TryLeaveRift(connectionId)
                ? new RiftStatusSnapshot { Status = OpStatus.Ok, IsReply = true }
                : RiftStatusSnapshot.Refused(OpStatus.Invalid, RiftError.InvalidRequest);
        }

        if (!this.IsIn(connectionId, _hubWorldId) || !_hub.TryReadRiftPlayer(connectionId, out Guid characterId, out _, out bool ready))
        {
            return RiftStatusSnapshot.Refused(OpStatus.Invalid, RiftError.InvalidRequest);
        }

        if (_doors.IsClosed && action is RiftAction.Open or RiftAction.Agree)
        {
            return RiftStatusSnapshot.Refused(OpStatus.Forbidden, RiftError.InvalidRequest);
        }

        if (action is RiftAction.Agree or RiftAction.Decline)
        {
            return this.AnswerRiftOffer(connectionId, characterId, ready, action == RiftAction.Agree);
        }

        if (action is not (RiftAction.Query or RiftAction.Open))
        {
            return RiftStatusSnapshot.Refused(OpStatus.Invalid, RiftError.InvalidRequest);
        }

        RiftError keeper = _hub.ValidateRiftKeeper(connectionId, npcNetworkId);
        if (keeper != RiftError.None)
        {
            return RiftStatusSnapshot.Refused(keeper == RiftError.OutOfRange ? OpStatus.OutOfRange : OpStatus.Invalid, keeper);
        }

        try
        {
            await _ledger.LoadAsync(characterId).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger?.StoreFailed(ex, "Rift progress");
            return RiftStatusSnapshot.Refused(OpStatus.Conflict, RiftError.Unavailable);
        }

        return action == RiftAction.Query
            ? this.QueryRift(characterId)
            : await this.OpenRiftAsync(connectionId, characterId, tier, table).ConfigureAwait(false);
    }

    private RiftStatusSnapshot QueryRift(Guid characterId)
    {
        lock (_riftGate)
        {
            if (this.FindRiftOfferLocked(characterId, out int self) is { } offer)
            {
                return this.RiftOfferStatusLocked(offer, self) with { IsReply = true };
            }
        }

        RiftProgressRecord row = _ledger.Get(characterId);
        return new RiftStatusSnapshot
        {
            Status = OpStatus.Ok,
            IsReply = true,
            BestTier = (byte)row.BestTier,
            MaxTier = (byte)RiftRules.OpenTierFor(row.BestTier),
            RewardsToday = (byte)Math.Min(row.TakenOn(RiftRules.DayOf(_draw.Now)), byte.MaxValue),
        };
    }

    private async ValueTask<RiftStatusSnapshot> OpenRiftAsync(ulong connectionId, Guid leaderId, byte tier, RiftTable table)
    {
        if (tier is < 1 or > RiftRules.MaxTier)
        {
            return RiftStatusSnapshot.Refused(OpStatus.Invalid, RiftError.InvalidRequest);
        }

        if (!this.Parties!.TryGetLeader(leaderId, out Guid leader) || leader != leaderId || !this.Parties.TryGetPartyId(leaderId, out long partyId))
        {
            return RiftStatusSnapshot.Refused(OpStatus.Forbidden, RiftError.NotLeader);
        }

        if (tier > RiftRules.OpenTierFor(_ledger.Get(leaderId).BestTier))
        {
            return RiftStatusSnapshot.Refused(OpStatus.Conflict, RiftError.TierLocked);
        }

        List<(Guid Id, string Name, ulong Connection)> candidates = this.CollectRiftCandidates(leaderId);
        if (candidates.Count < RiftRules.MinMembers)
        {
            return RiftStatusSnapshot.Refused(OpStatus.Conflict, RiftError.NotEnoughMembers);
        }

        try
        {
            foreach ((Guid id, _, _) in candidates)
            {
                await _ledger.LoadAsync(id).ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger?.StoreFailed(ex, "Rift progress");
            return RiftStatusSnapshot.Refused(OpStatus.Conflict, RiftError.Unavailable);
        }

        (RiftModifier First, RiftModifier Second) rolled = _draw.Roll();
        Guid[] ids = new Guid[candidates.Count];
        for (int i = 0; i < ids.Length; i++)
        {
            ids[i] = candidates[i].Id;
        }

        bool alreadyInRift = this.IsInRift(ids); // Takes the rift world's lock, so before ours.
        lock (_riftGate)
        {
            if (_riftStarting.Contains(partyId) || this.IsRiftOfferedLocked(partyId) || alreadyInRift)
            {
                return RiftStatusSnapshot.Refused(OpStatus.Conflict, RiftError.InvalidRequest);
            }

            DateTimeOffset now = _draw.Now;
            if (!_ledger.TryGetHeld(leaderId, ids, now, out RiftModifier first, out RiftModifier second, out DateTimeOffset drawn))
            {
                (first, second) = rolled;
                drawn = now;
            }

            _ledger.Hold(ids, first, second, now, TimeSpan.FromSeconds(table.HeldModifierSeconds), drawn);
            RiftOffer offer = new(partyId, leaderId, tier, first, second, _riftTicks + ((ulong)table.OfferSeconds * _tickRate));
            foreach ((Guid id, string name, ulong connection) in candidates)
            {
                RiftCandidate candidate = new(id, name) { ConnectionId = connection };
                if (id == leaderId)
                {
                    candidate.AgreedOn = connectionId;
                }

                offer.Members.Add(candidate);
            }

            _riftOffers.Add(offer);
            string leaderName = offer.Members.Find(m => m.CharacterId == leaderId)!.Name;
            int self = 0;
            for (int i = 0; i < offer.Members.Count; i++)
            {
                if (offer.Members[i].CharacterId == leaderId)
                {
                    self = i;
                }
                else
                {
                    _notices()?.Notify(offer.Members[i].ConnectionId, SystemNoticeKind.RiftOffered, leaderName);
                }
            }

            this.PushRiftOfferLocked(offer);
            return this.RiftOfferStatusLocked(offer, self) with { IsReply = true };
        }
    }

    // The party members in Skyhaven now, in join order.
    private List<(Guid Id, string Name, ulong Connection)> CollectRiftCandidates(Guid leaderId)
    {
        Span<PartyMemberRef> members = stackalloc PartyMemberRef[PartyRewardSplit.MaxMembers];
        int count = this.Parties!.CopyMembers(leaderId, members);
        List<(Guid, string, ulong)> candidates = new(count);
        for (int i = 0; i < count; i++)
        {
            if (members[i].ConnectionId != 0UL &&
                this.IsIn(members[i].ConnectionId, _hubWorldId) &&
                _hub.TryReadRiftPlayer(members[i].ConnectionId, out Guid id, out string name, out _) &&
                id == members[i].CharacterId)
            {
                candidates.Add((id, name, members[i].ConnectionId));
            }
        }

        return candidates;
    }

    private bool IsInRift(Guid[] characterIds)
    {
        foreach (Guid id in characterIds)
        {
            if (_rift.HasRiftMember(id))
            {
                return true;
            }
        }

        return false;
    }

    private bool IsRiftOfferedLocked(long partyId)
    {
        foreach (RiftOffer offer in _riftOffers)
        {
            if (offer.PartyId == partyId)
            {
                return true;
            }
        }

        return false;
    }

    // The offer of the party the character is in now, if it lists them: a party left behind may still list them.
    private RiftOffer? FindRiftOfferLocked(Guid characterId, out int self)
    {
        if (this.Parties!.TryGetPartyId(characterId, out long partyId))
        {
            foreach (RiftOffer offer in _riftOffers)
            {
                if (offer.PartyId != partyId)
                {
                    continue;
                }

                for (int i = 0; i < offer.Members.Count; i++)
                {
                    if (offer.Members[i].CharacterId == characterId)
                    {
                        self = i;
                        return offer;
                    }
                }
            }
        }

        self = -1;
        return null;
    }

    private RiftStatusSnapshot AnswerRiftOffer(ulong connectionId, Guid characterId, bool ready, bool agree)
    {
        RiftOffer? start = null;
        RiftStatusSnapshot reply;
        lock (_riftGate)
        {
            RiftOffer? offer = this.FindRiftOfferLocked(characterId, out int self);
            if (offer is null)
            {
                return RiftStatusSnapshot.Refused(OpStatus.Invalid, RiftError.InvalidRequest);
            }

            RiftCandidate member = offer.Members[self];
            member.ConnectionId = connectionId;
            if (agree)
            {
                if (!ready)
                {
                    return RiftStatusSnapshot.Refused(OpStatus.Forbidden, RiftError.Busy);
                }

                if (offer.Tier > RiftRules.OpenTierFor(_ledger.Get(characterId).BestTier))
                {
                    return RiftStatusSnapshot.Refused(OpStatus.Conflict, RiftError.TierLocked);
                }

                member.AgreedOn = connectionId;
                member.HasDeclined = false;
            }
            else if (characterId == offer.LeaderId)
            {
                this.CancelRiftOfferLocked(offer, RiftEndReason.Cancelled);
                return Cancelled;
            }
            else
            {
                member.AgreedOn = 0UL;
                member.HasDeclined = true;
            }

            int agreed = offer.AgreedCount;
            bool allAnswered = AllAnswered(offer);
            // The reply goes out last, so it must not show an offer this answer has closed.
            if (agreed >= RiftRules.MaxMembers || (allAnswered && agreed >= RiftRules.MinMembers))
            {
                start = offer;
                _ = _riftOffers.Remove(offer);
                _ = _riftStarting.Add(offer.PartyId);
                reply = new RiftStatusSnapshot { Status = OpStatus.Ok, IsReply = true };
            }
            else if (allAnswered)
            {
                this.CancelRiftOfferLocked(offer, RiftEndReason.Cancelled);
                reply = Cancelled;
            }
            else
            {
                reply = this.RiftOfferStatusLocked(offer, self) with { IsReply = true };
                this.PushRiftOfferLocked(offer);
            }
        }

        if (start is not null)
        {
            _ = this.StartRiftAsync(start);
        }

        return reply;
    }

    // Who is asked and gone has answered: they cannot agree until they are back.
    private static bool AllAnswered(RiftOffer offer)
    {
        foreach (RiftCandidate member in offer.Members)
        {
            if (member.AgreedOn == 0UL && !member.HasDeclined && (member.ConnectionId != 0UL || member.CharacterId == offer.LeaderId))
            {
                return false;
            }
        }

        return true;
    }

    private static RiftStatusSnapshot Cancelled =>
        new() { Status = OpStatus.Ok, IsReply = true, Phase = RiftPhase.Ended, EndReason = RiftEndReason.Cancelled };

    /// <summary>Counts the offers down, one world tick at a time.</summary>
    public void Step()
    {
        _riftTicks++;
        if (this.Parties is not { } parties)
        {
            return;
        }

        List<RiftOffer>? starting = null;
        lock (_riftGate)
        {
            if (_riftOffers.Count == 0)
            {
                return;
            }

            Span<PartyMemberRef> members = stackalloc PartyMemberRef[PartyRewardSplit.MaxMembers];
            for (int i = _riftOffers.Count - 1; i >= 0; i--)
            {
                RiftOffer offer = _riftOffers[i];
                if (!parties.Exists(offer.PartyId))
                {
                    this.CancelRiftOfferLocked(offer, RiftEndReason.PartyDisbanded);
                    continue;
                }

                // A closing server sends no party in; one already setting out goes on.
                if (_doors.IsClosed)
                {
                    this.CancelRiftOfferLocked(offer, RiftEndReason.Cancelled);
                    continue;
                }

                if (!parties.TryGetPartyId(offer.LeaderId, out long leaderParty) || leaderParty != offer.PartyId)
                {
                    this.CancelRiftOfferLocked(offer, RiftEndReason.Cancelled);
                    continue;
                }

                // A member who reconnected, left Skyhaven or left the party has to agree again.
                foreach (RiftCandidate member in offer.Members)
                {
                    ulong connection = 0UL;
                    int count = parties.CopyMembers(member.CharacterId, members);
                    for (int m = 0; m < count; m++)
                    {
                        if (members[m].CharacterId == member.CharacterId)
                        {
                            connection = members[m].ConnectionId;
                        }
                    }

                    if (connection != 0UL &&
                        (!parties.TryGetPartyId(member.CharacterId, out long partyId) || partyId != offer.PartyId ||
                         !this.IsIn(connection, _hubWorldId)))
                    {
                        connection = 0UL;
                    }

                    if (member.ConnectionId != connection)
                    {
                        if (member.ConnectionId != 0UL && connection == 0UL)
                        {
                            // Still online somewhere (left the party or Skyhaven): their window must not stay open.
                            RiftStatusSnapshot closed = new() { Status = OpStatus.Ok, Phase = RiftPhase.Ended, EndReason = RiftEndReason.Cancelled };
                            _outbound.SendRiftStatus(member.ConnectionId, in closed);
                        }

                        member.ConnectionId = connection;
                        member.LastSent = default;
                    }

                    if (member.AgreedOn != 0UL && member.AgreedOn != connection)
                    {
                        member.AgreedOn = 0UL;
                    }
                }

                if (_riftTicks < offer.ExpiresTick && !AllAnswered(offer))
                {
                    this.PushRiftOfferLocked(offer);
                }
                else if (offer.AgreedCount >= RiftRules.MinMembers)
                {
                    _riftOffers.RemoveAt(i);
                    _ = _riftStarting.Add(offer.PartyId);
                    (starting ??= []).Add(offer);
                }
                else
                {
                    this.CancelRiftOfferLocked(offer, RiftEndReason.Cancelled);
                }
            }
        }

        for (int i = 0; starting is not null && i < starting.Count; i++)
        {
            _ = this.StartRiftAsync(starting[i]);
        }
    }

    private async Task StartRiftAsync(RiftOffer offer)
    {
        List<Guid> arrived = new(RiftRules.MaxMembers);
        try
        {
            List<(Guid Id, string Name)> going = new(RiftRules.MaxMembers);
            List<ulong> connections = new(RiftRules.MaxMembers);
            foreach (RiftCandidate member in offer.Members)
            {
                if (going.Count < RiftRules.MaxMembers &&
                    member.AgreedOn != 0UL &&
                    this.Parties!.TryGetPartyId(member.CharacterId, out long partyId) && partyId == offer.PartyId &&
                    this.IsIn(member.AgreedOn, _hubWorldId) &&
                    _hub.TryReadRiftPlayer(member.AgreedOn, out Guid id, out _, out bool ready) &&
                    id == member.CharacterId && ready)
                {
                    going.Add((id, member.Name));
                    connections.Add(member.AgreedOn);
                }
            }

            int zone = going.Count < RiftRules.MinMembers ? -1 : _rift.TryReserveRift(offer.PartyId, offer.Tier, offer.First, offer.Second, going);
            if (zone < 0)
            {
                this.SendRiftOfferEnd(offer, going.Count < RiftRules.MinMembers ? RiftEndReason.Cancelled : RiftEndReason.Full);
                return;
            }

            try
            {
                for (int i = 0; i < going.Count; i++)
                {
                    (int x, int y) = RiftArenaLayout.GetEntryTile(zone, 0, i);
                    Vector2 entry = new((x + 0.5f) * _tileSize, (y + 0.5f) * _tileSize);
                    WorldTransferOutcome transfer = await _journeys
                        .TravelAsync(new WorldJourney(connections[i], _riftWorldId, WorldTransferPurpose.Rift) { Destination = entry })
                        .ConfigureAwait(false);
                    if (transfer.Status == OpStatus.Ok)
                    {
                        arrived.Add(going[i].Id);
                    }
                }
            }
            finally
            {
                _rift.BeginRift(zone, offer.PartyId, arrived);
            }

            // Those offered who did not arrive see the offer closed.
            this.SendRiftOfferEnd(offer, RiftEndReason.Cancelled, arrived);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Nobody awaits a start: whoever is not in the rift learns here that the offer is over.
            _logger?.LogError(ex, "Starting a rift for party {PartyId} failed.", offer.PartyId);
            this.SendRiftOfferEnd(offer, RiftEndReason.Cancelled, arrived.Count == 0 ? null : arrived);
        }
        finally
        {
            lock (_riftGate)
            {
                _ = _riftStarting.Remove(offer.PartyId);
            }
        }
    }

    private void CancelRiftOfferLocked(RiftOffer offer, RiftEndReason reason)
    {
        _ = _riftOffers.Remove(offer);
        this.SendRiftOfferEnd(offer, reason);
    }

    private void SendRiftOfferEnd(RiftOffer offer, RiftEndReason reason, List<Guid>? except = null)
    {
        RiftStatusSnapshot status = new()
        {
            Status = OpStatus.Ok,
            Phase = RiftPhase.Ended,
            EndReason = reason,
            Tier = (byte)offer.Tier,
        };
        foreach (RiftCandidate member in offer.Members)
        {
            if (member.ConnectionId == 0UL || except?.Contains(member.CharacterId) == true)
            {
                continue;
            }

            _outbound.SendRiftStatus(member.ConnectionId, in status);
            if (except is null)
            {
                _notices()?.Notify(member.ConnectionId, reason == RiftEndReason.Full ? SystemNoticeKind.RiftFull : SystemNoticeKind.RiftCancelled);
            }
        }
    }

    private RiftStatusSnapshot RiftOfferStatusLocked(RiftOffer offer, int self)
    {
        int agreed = 0;
        int away = 0;
        for (int i = 0; i < offer.Members.Count; i++)
        {
            agreed |= offer.Members[i].AgreedOn != 0UL ? 1 << i : 0;
            away |= offer.Members[i].ConnectionId == 0UL || offer.Members[i].HasDeclined ? 1 << i : 0;
        }

        RiftProgressRecord row = _ledger.Get(offer.Members[self].CharacterId);
        ulong left = offer.ExpiresTick > _riftTicks ? offer.ExpiresTick - _riftTicks : 0UL;
        return new RiftStatusSnapshot
        {
            Status = OpStatus.Ok,
            Phase = RiftPhase.Offer,
            Tier = (byte)offer.Tier,
            Level = (byte)RiftRules.LevelOf(offer.Tier),
            FirstModifier = offer.First,
            SecondModifier = offer.Second,
            SecondsLeft = (ushort)((left + _tickRate - 1UL) / _tickRate),
            BestTier = (byte)row.BestTier,
            MaxTier = (byte)RiftRules.OpenTierFor(row.BestTier),
            RewardsToday = (byte)Math.Min(row.TakenOn(RiftRules.DayOf(_draw.Now)), byte.MaxValue),
            SelfIndex = (byte)self,
            MemberCount = (byte)offer.Members.Count,
            AgreedMask = (byte)agreed,
            AwayMask = (byte)away,
            Member0 = offer.Members[0].Name,
            Member1 = offer.Members.Count > 1 ? offer.Members[1].Name : null,
            Member2 = offer.Members.Count > 2 ? offer.Members[2].Name : null,
            Member3 = offer.Members.Count > 3 ? offer.Members[3].Name : null,
            Member4 = offer.Members.Count > 4 ? offer.Members[4].Name : null,
        };
    }

    private void PushRiftOfferLocked(RiftOffer offer)
    {
        for (int i = 0; i < offer.Members.Count; i++)
        {
            RiftCandidate member = offer.Members[i];
            if (member.ConnectionId == 0UL)
            {
                continue;
            }

            RiftStatusSnapshot status = this.RiftOfferStatusLocked(offer, i);
            if (status != member.LastSent)
            {
                member.LastSent = status;
                _outbound.SendRiftStatus(member.ConnectionId, in status);
            }
        }
    }

    private bool IsIn(ulong connectionId, string worldId) =>
        string.Equals(_journeys.WorldIdOf(connectionId), worldId, StringComparison.OrdinalIgnoreCase);
}
