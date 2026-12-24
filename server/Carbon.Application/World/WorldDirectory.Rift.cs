// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World.Rift;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Contracts.Social;
using Carbon.Economy.Rift;
using Carbon.Items.Rift;
using Carbon.Maps.Rift;
using Carbon.Progression.Rewards;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World;

/// <summary>
/// Rift offers (ADR-106 D1, D5): opened by a party leader at the Rift Keeper of Skyhaven, agreed by two to four members
/// who are all in Skyhaven, then run in the rift world. Offers live in memory, under their own lock, which may take a
/// world's lock; no world takes it.
/// </summary>
public sealed partial class WorldDirectory
{
    private readonly System.Threading.Lock _riftGate = new();
    private readonly List<RiftOffer> _riftOffers = [];
    private readonly HashSet<long> _riftStarting = [];
    private AuthoritativeWorld? _riftWorld;
    private ulong _riftTicks;

    private void AttachRift()
    {
        for (int i = 0; i < _worldList.Count; i++)
        {
            if (_worldList[i].IsRiftWorld)
            {
                _riftWorld = _worldList[i];
                _riftWorld.SetTowerReturnCallback(this.ReturnFromRiftAsync);
            }
        }
    }

    /// <summary>Sends a character saved in a rift to Skyhaven unless their run still has their place (ADR-106 D7).</summary>
    private CharacterRecord LeaveEndedRift(CharacterRecord character)
    {
        if (_riftWorld is null ||
            !string.Equals(character.WorldId, _riftWorld.WorldId, StringComparison.OrdinalIgnoreCase) ||
            _riftWorld.HasRiftMember(character.Id))
        {
            return character;
        }

        Vector2 spawn = this.DefaultWorld.DefaultSpawnWorldPosition;
        return character with { WorldId = _defaultWorldId, PositionX = spawn.X, PositionY = spawn.Y };
    }

    private async Task ReturnFromRiftAsync(ulong connectionId)
    {
        if (!ReferenceEquals(this.ResolveForConnection(connectionId), _riftWorld))
        {
            return;
        }

        try
        {
            _ = await this.ExecuteWorldTransferAsync(
                connectionId,
                _defaultWorldId,
                requirePortalTile: null,
                this.DefaultWorld.DefaultSpawnWorldPosition,
                notifyOutbound: true,
                CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // The player has arrived; only the save failed, and the next flush retries it.
            _logger?.LogWarning(ex, "Saving a player returned from a rift failed.");
        }
    }

    /// <inheritdoc/>
    public async ValueTask<RiftStatusSnapshot> SubmitRiftCommandAsync(ulong connectionId, RiftAction action, ulong npcNetworkId, byte tier)
    {
        if (_riftWorld is not { RiftLedger: { } ledger, RiftTable: { } table } || _parties is null)
        {
            return RiftStatusSnapshot.Refused(OpStatus.NotFound, RiftError.Unavailable);
        }

        AuthoritativeWorld source = this.ResolveForConnection(connectionId);
        if (action == RiftAction.Leave)
        {
            return ReferenceEquals(source, _riftWorld) && _riftWorld.TryLeaveRift(connectionId)
                ? new RiftStatusSnapshot { Status = OpStatus.Ok, IsReply = true }
                : RiftStatusSnapshot.Refused(OpStatus.Invalid, RiftError.InvalidRequest);
        }

        if (!ReferenceEquals(source, this.DefaultWorld) || !source.TryReadRiftPlayer(connectionId, out Guid characterId, out _, out bool ready))
        {
            return RiftStatusSnapshot.Refused(OpStatus.Invalid, RiftError.InvalidRequest);
        }

        if (_shutdownDoors.IsClosed && action is RiftAction.Open or RiftAction.Agree)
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

        RiftError keeper = source.ValidateRiftKeeper(connectionId, npcNetworkId);
        if (keeper != RiftError.None)
        {
            return RiftStatusSnapshot.Refused(keeper == RiftError.OutOfRange ? OpStatus.OutOfRange : OpStatus.Invalid, keeper);
        }

        try
        {
            await ledger.LoadAsync(characterId).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _riftWorld.LogRiftStoreFailure(ex);
            return RiftStatusSnapshot.Refused(OpStatus.Conflict, RiftError.Unavailable);
        }

        return action == RiftAction.Query
            ? this.QueryRift(characterId, ledger)
            : await this.OpenRiftAsync(connectionId, characterId, tier, ledger, table).ConfigureAwait(false);
    }

    private RiftStatusSnapshot QueryRift(Guid characterId, RiftLedger ledger)
    {
        lock (_riftGate)
        {
            if (this.FindRiftOfferLocked(characterId, out int self) is { } offer)
            {
                return this.RiftOfferStatusLocked(offer, self, ledger) with { IsReply = true };
            }
        }

        RiftProgressRecord row = ledger.Get(characterId);
        return new RiftStatusSnapshot
        {
            Status = OpStatus.Ok,
            IsReply = true,
            BestTier = (byte)row.BestTier,
            MaxTier = (byte)RiftRules.OpenTierFor(row.BestTier),
            RewardsToday = (byte)Math.Min(row.TakenOn(RiftRules.DayOf(_riftWorld!.RiftNow)), byte.MaxValue),
        };
    }

    private async ValueTask<RiftStatusSnapshot> OpenRiftAsync(ulong connectionId, Guid leaderId, byte tier, RiftLedger ledger, RiftTable table)
    {
        if (tier is < 1 or > RiftRules.MaxTier)
        {
            return RiftStatusSnapshot.Refused(OpStatus.Invalid, RiftError.InvalidRequest);
        }

        if (!_parties!.TryGetLeader(leaderId, out Guid leader) || leader != leaderId || !_parties.TryGetPartyId(leaderId, out long partyId))
        {
            return RiftStatusSnapshot.Refused(OpStatus.Forbidden, RiftError.NotLeader);
        }

        if (tier > RiftRules.OpenTierFor(ledger.Get(leaderId).BestTier))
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
                await ledger.LoadAsync(id).ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _riftWorld!.LogRiftStoreFailure(ex);
            return RiftStatusSnapshot.Refused(OpStatus.Conflict, RiftError.Unavailable);
        }

        (RiftModifier First, RiftModifier Second) rolled = _riftWorld!.RollRiftModifiers();
        Guid[] ids = new Guid[candidates.Count];
        for (int i = 0; i < ids.Length; i++)
        {
            ids[i] = candidates[i].Id;
        }

        lock (_riftGate)
        {
            if (_riftStarting.Contains(partyId) || this.IsRiftOfferedLocked(partyId) || this.IsInRift(ids))
            {
                return RiftStatusSnapshot.Refused(OpStatus.Conflict, RiftError.InvalidRequest);
            }

            DateTimeOffset now = _riftWorld.RiftNow;
            if (!ledger.TryGetHeld(leaderId, ids, now, out RiftModifier first, out RiftModifier second, out DateTimeOffset drawn))
            {
                (first, second) = rolled;
                drawn = now;
            }

            ledger.Hold(ids, first, second, now, TimeSpan.FromSeconds(table.HeldModifierSeconds), drawn);
            RiftOffer offer = new(partyId, leaderId, tier, first, second, _riftTicks + ((ulong)table.OfferSeconds * this.TickRate));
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
                    _riftWorld.Notices?.Notify(offer.Members[i].ConnectionId, SystemNoticeKind.RiftOffered, leaderName);
                }
            }

            this.PushRiftOfferLocked(offer, ledger);
            return this.RiftOfferStatusLocked(offer, self, ledger) with { IsReply = true };
        }
    }

    // The party members in Skyhaven now, in join order.
    private List<(Guid Id, string Name, ulong Connection)> CollectRiftCandidates(Guid leaderId)
    {
        Span<PartyMemberRef> members = stackalloc PartyMemberRef[PartyRewardSplit.MaxMembers];
        int count = _parties!.CopyMembers(leaderId, members);
        List<(Guid, string, ulong)> candidates = new(count);
        for (int i = 0; i < count; i++)
        {
            if (members[i].ConnectionId != 0UL &&
                ReferenceEquals(this.ResolveForConnection(members[i].ConnectionId), this.DefaultWorld) &&
                this.DefaultWorld.TryReadRiftPlayer(members[i].ConnectionId, out Guid id, out string name, out _) &&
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
            if (_riftWorld!.HasRiftMember(id))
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

    private RiftOffer? FindRiftOfferLocked(Guid characterId, out int self)
    {
        foreach (RiftOffer offer in _riftOffers)
        {
            for (int i = 0; i < offer.Members.Count; i++)
            {
                if (offer.Members[i].CharacterId == characterId)
                {
                    self = i;
                    return offer;
                }
            }
        }

        self = -1;
        return null;
    }

    private RiftStatusSnapshot AnswerRiftOffer(ulong connectionId, Guid characterId, bool ready, bool agree)
    {
        RiftLedger ledger = _riftWorld!.RiftLedger!;
        RiftOffer? start = null;
        RiftStatusSnapshot reply;
        lock (_riftGate)
        {
            RiftOffer? offer = this.FindRiftOfferLocked(characterId, out int self);
            if (offer is null || !_parties!.TryGetPartyId(characterId, out long partyId) || partyId != offer.PartyId)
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

                if (offer.Tier > RiftRules.OpenTierFor(ledger.Get(characterId).BestTier))
                {
                    return RiftStatusSnapshot.Refused(OpStatus.Conflict, RiftError.TierLocked);
                }

                member.AgreedOn = connectionId;
                member.HasDeclined = false;
            }
            else if (characterId == offer.LeaderId)
            {
                this.CancelRiftOfferLocked(offer, RiftEndReason.Cancelled);
                return new RiftStatusSnapshot { Status = OpStatus.Ok, IsReply = true, Phase = RiftPhase.Ended, EndReason = RiftEndReason.Cancelled };
            }
            else
            {
                member.AgreedOn = 0UL;
                member.HasDeclined = true;
            }

            reply = this.RiftOfferStatusLocked(offer, self, ledger) with { IsReply = true };
            int agreed = offer.AgreedCount;
            bool allAnswered = offer.Members.TrueForAll(m => m.AgreedOn != 0UL || m.HasDeclined);
            if (agreed >= RiftRules.MaxMembers || (allAnswered && agreed >= RiftRules.MinMembers))
            {
                start = offer;
                _ = _riftOffers.Remove(offer);
                _ = _riftStarting.Add(offer.PartyId);
            }
            else if (allAnswered)
            {
                this.CancelRiftOfferLocked(offer, RiftEndReason.Cancelled);
            }
            else
            {
                this.PushRiftOfferLocked(offer, ledger);
            }
        }

        if (start is not null)
        {
            _ = this.StartRiftAsync(start);
        }

        return reply;
    }

    private void StepRiftOffers()
    {
        _riftTicks++;
        if (_riftWorld is null || _parties is null)
        {
            return;
        }

        List<RiftOffer>? starting = null;
        lock (_riftGate)
        {
            if (_riftOffers.Count == 0 || _riftWorld.RiftLedger is not { } ledger)
            {
                return;
            }

            Span<PartyMemberRef> members = stackalloc PartyMemberRef[PartyRewardSplit.MaxMembers];
            for (int i = _riftOffers.Count - 1; i >= 0; i--)
            {
                RiftOffer offer = _riftOffers[i];
                if (!_parties.Exists(offer.PartyId))
                {
                    this.CancelRiftOfferLocked(offer, RiftEndReason.PartyDisbanded);
                    continue;
                }

                // A member who reconnected, left Skyhaven or left the party has to agree again.
                foreach (RiftCandidate member in offer.Members)
                {
                    ulong connection = 0UL;
                    int count = _parties.CopyMembers(member.CharacterId, members);
                    for (int m = 0; m < count; m++)
                    {
                        if (members[m].CharacterId == member.CharacterId)
                        {
                            connection = members[m].ConnectionId;
                        }
                    }

                    if (connection != 0UL &&
                        (!_parties.TryGetPartyId(member.CharacterId, out long partyId) || partyId != offer.PartyId ||
                         !ReferenceEquals(this.ResolveForConnection(connection), this.DefaultWorld)))
                    {
                        connection = 0UL;
                    }

                    if (member.ConnectionId != connection)
                    {
                        if (member.ConnectionId != 0UL && connection == 0UL)
                        {
                            // Still online somewhere (left the party or Skyhaven): their window must not stay open.
                            RiftStatusSnapshot closed = new() { Status = OpStatus.Ok, Phase = RiftPhase.Ended, EndReason = RiftEndReason.Cancelled };
                            _riftWorld.OutboundSink.SendRiftStatus(member.ConnectionId, in closed);
                        }

                        member.ConnectionId = connection;
                        member.LastSent = default;
                    }

                    if (member.AgreedOn != 0UL && member.AgreedOn != connection)
                    {
                        member.AgreedOn = 0UL;
                    }
                }

                if (_riftTicks < offer.ExpiresTick)
                {
                    this.PushRiftOfferLocked(offer, ledger);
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
        try
        {
            AuthoritativeWorld rift = _riftWorld!;
            List<(Guid Id, string Name)> going = new(RiftRules.MaxMembers);
            List<ulong> connections = new(RiftRules.MaxMembers);
            foreach (RiftCandidate member in offer.Members)
            {
                if (going.Count < RiftRules.MaxMembers &&
                    member.AgreedOn != 0UL &&
                    _parties!.TryGetPartyId(member.CharacterId, out long partyId) && partyId == offer.PartyId &&
                    ReferenceEquals(this.ResolveForConnection(member.AgreedOn), this.DefaultWorld) &&
                    this.DefaultWorld.TryReadRiftPlayer(member.AgreedOn, out Guid id, out _, out bool ready) &&
                    id == member.CharacterId && ready)
                {
                    going.Add((id, member.Name));
                    connections.Add(member.AgreedOn);
                }
            }

            int zone = going.Count < RiftRules.MinMembers ? -1 : rift.TryReserveRift(offer.PartyId, offer.Tier, offer.First, offer.Second, going);
            if (zone < 0)
            {
                this.SendRiftOfferEnd(offer, going.Count < RiftRules.MinMembers ? RiftEndReason.Cancelled : RiftEndReason.Full);
                return;
            }

            List<Guid> arrived = new(going.Count);
            try
            {
                for (int i = 0; i < going.Count; i++)
                {
                    (int x, int y) = RiftArenaLayout.GetEntryTile(zone, 0, i);
                    Vector2 entry = new((x + 0.5f) * rift.TileSize, (y + 0.5f) * rift.TileSize);
                    try
                    {
                        WorldTransferOutcome transfer = await this.ExecuteWorldTransferAsync(
                            connections[i],
                            rift.WorldId,
                            requirePortalTile: null,
                            entry,
                            notifyOutbound: true,
                            CancellationToken.None,
                            intoRift: true).ConfigureAwait(false);
                        if (transfer.Status == OpStatus.Ok)
                        {
                            arrived.Add(going[i].Id);
                        }
                    }
                    catch (Exception ex) when (ex is not OutOfMemoryException)
                    {
                        _logger?.LogWarning(ex, "Saving a player brought into a rift failed.");
                        arrived.Add(going[i].Id); // They have arrived; only the save failed.
                    }
                }
            }
            finally
            {
                rift.BeginRift(zone, offer.PartyId, arrived);
            }

            // Those offered who did not go see the offer closed.
            this.SendRiftOfferEnd(offer, RiftEndReason.Cancelled, going);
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

    private void SendRiftOfferEnd(RiftOffer offer, RiftEndReason reason, List<(Guid Id, string Name)>? except = null)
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
            if (member.ConnectionId == 0UL || except?.Exists(m => m.Id == member.CharacterId) == true)
            {
                continue;
            }

            _riftWorld!.OutboundSink.SendRiftStatus(member.ConnectionId, in status);
            if (except is null)
            {
                _riftWorld.Notices?.Notify(member.ConnectionId, reason == RiftEndReason.Full ? SystemNoticeKind.RiftFull : SystemNoticeKind.RiftCancelled);
            }
        }
    }

    private RiftStatusSnapshot RiftOfferStatusLocked(RiftOffer offer, int self, RiftLedger ledger)
    {
        int agreed = 0;
        int away = 0;
        for (int i = 0; i < offer.Members.Count; i++)
        {
            agreed |= offer.Members[i].AgreedOn != 0UL ? 1 << i : 0;
            away |= offer.Members[i].ConnectionId == 0UL || offer.Members[i].HasDeclined ? 1 << i : 0;
        }

        RiftProgressRecord row = ledger.Get(offer.Members[self].CharacterId);
        ulong left = offer.ExpiresTick > _riftTicks ? offer.ExpiresTick - _riftTicks : 0UL;
        return new RiftStatusSnapshot
        {
            Status = OpStatus.Ok,
            Phase = RiftPhase.Offer,
            Tier = (byte)offer.Tier,
            Level = (byte)RiftRules.LevelOf(offer.Tier),
            FirstModifier = offer.First,
            SecondModifier = offer.Second,
            SecondsLeft = (ushort)((left + this.TickRate - 1UL) / this.TickRate),
            BestTier = (byte)row.BestTier,
            MaxTier = (byte)RiftRules.OpenTierFor(row.BestTier),
            RewardsToday = (byte)Math.Min(row.TakenOn(RiftRules.DayOf(_riftWorld!.RiftNow)), byte.MaxValue),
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

    private void PushRiftOfferLocked(RiftOffer offer, RiftLedger ledger)
    {
        for (int i = 0; i < offer.Members.Count; i++)
        {
            RiftCandidate member = offer.Members[i];
            if (member.ConnectionId == 0UL)
            {
                continue;
            }

            RiftStatusSnapshot status = this.RiftOfferStatusLocked(offer, i, ledger);
            if (status != member.LastSent)
            {
                member.LastSent = status;
                _riftWorld!.OutboundSink.SendRiftStatus(member.ConnectionId, in status);
            }
        }
    }
}
