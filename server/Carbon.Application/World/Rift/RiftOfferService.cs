// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World.Arenas;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Items.Rift;

namespace Carbon.Application.World.Rift;

/// <summary>
/// Rift offers (ADR-106 D1, D5): opened by a party leader at the Rift Keeper of Skyhaven, agreed by two to four members
/// who are all in Skyhaven, then run in the rift world. Offers live in memory, under their own lock; no world is called
/// while it is held, so it is never held together with a world's lock.
/// </summary>
internal sealed class RiftOfferService
{
    private readonly RiftOffers _offers;
    private readonly RiftSetOut _setOut;
    private readonly RiftAdmission _rift;
    private readonly RiftKeeperDesk _hub;
    private readonly RiftLedger _ledger;
    private readonly RiftAttendance _attendance;
    private readonly ArenaTicks _ticks;
    private readonly ShutdownDoors _doors;
    private readonly RiftOpening _opening;
    private readonly RiftProgressLoads _loads;
    private readonly RiftTelling _telling;

    /// <summary>Initializes the offers of one rift world.</summary>
    /// <param name="offers">The offers there are.</param>
    /// <param name="setOut">Takes a party into the rift.</param>
    /// <param name="attendance">Who of a party stands in Skyhaven.</param>
    /// <param name="rift">The way into the runs of the rift world.</param>
    /// <param name="hub">Where offers are made: the Rift Keeper and the players of Skyhaven.</param>
    /// <param name="ledger">The rift world's progress and held pairs.</param>
    /// <param name="opening">Opens an offer.</param>
    /// <param name="loads">Reads progress from the store.</param>
    /// <param name="telling">What players are told of offers.</param>
    /// <param name="ticks">The time of the rift world.</param>
    /// <param name="doors">A stopping server takes no new offer.</param>
    public RiftOfferService(
        RiftOffers offers,
        RiftSetOut setOut,
        RiftAttendance attendance,
        RiftAdmission rift,
        RiftKeeperDesk hub,
        RiftLedger ledger,
        RiftOpening opening,
        RiftProgressLoads loads,
        RiftTelling telling,
        ArenaTicks ticks,
        ShutdownDoors doors)
    {
        _offers = offers;
        _setOut = setOut;
        _attendance = attendance;
        _rift = rift;
        _hub = hub;
        _ledger = ledger;
        _opening = opening;
        _loads = loads;
        _telling = telling;
        _ticks = ticks;
        _doors = doors;
    }

    /// <summary>Answers one request of a player about rifts.</summary>
    public async ValueTask<RiftStatusSnapshot> SubmitAsync(ulong connectionId, RiftAction action, ulong npcNetworkId, byte tier)
    {
        if (!_opening.IsOffering)
        {
            return RiftStatusSnapshot.Refused(OpStatus.NotFound, RiftError.Unavailable);
        }

        if (action == RiftAction.Leave)
        {
            return _rift.TryLeaveRift(connectionId)
                ? new RiftStatusSnapshot { Status = OpStatus.Ok, IsReply = true }
                : RiftStatusSnapshot.Refused(OpStatus.Invalid, RiftError.InvalidRequest);
        }

        if (!_attendance.TryReadRequester(connectionId, out Guid characterId, out bool ready))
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

        if (!await _loads.TryLoadAsync(characterId).ConfigureAwait(false))
        {
            return RiftStatusSnapshot.Refused(OpStatus.Conflict, RiftError.Unavailable);
        }

        return action == RiftAction.Query
            ? this.QueryRift(characterId)
            : await _opening.OpenAsync(connectionId, characterId, tier).ConfigureAwait(false);
    }

    private RiftStatusSnapshot QueryRift(Guid characterId)
    {
        lock (_offers.Gate)
        {
            if (this.FindRiftOfferLocked(characterId, out int self) is { } offer)
            {
                return _telling.StatusLocked(offer, self) with { IsReply = true };
            }
        }

        return _telling.Progress(characterId);
    }

    private RiftOffer? FindRiftOfferLocked(Guid characterId, out int self)
    {
        self = -1;
        return _attendance.TryGetParty(characterId, out long partyId) ? _offers.FindLocked(partyId, characterId, out self) : null;
    }

    private RiftStatusSnapshot AnswerRiftOffer(ulong connectionId, Guid characterId, bool ready, bool agree)
    {
        RiftOffer? start = null;
        RiftStatusSnapshot reply;
        lock (_offers.Gate)
        {
            RiftOffer? offer = this.FindRiftOfferLocked(characterId, out int self);
            if (offer is null)
            {
                return RiftStatusSnapshot.Refused(OpStatus.Invalid, RiftError.InvalidRequest);
            }

            offer.Seen(characterId, connectionId);
            if (agree)
            {
                if (!ready)
                {
                    return RiftStatusSnapshot.Refused(OpStatus.Forbidden, RiftError.Busy);
                }

                if (!RiftRules.IsOpenTo(offer.Tier, _ledger.Get(characterId).BestTier))
                {
                    return RiftStatusSnapshot.Refused(OpStatus.Conflict, RiftError.TierLocked);
                }

                offer.Agree(characterId, connectionId);
            }
            else
            {
                offer.Decline(characterId, connectionId);
            }

            // The reply goes out last, so it must not show an offer this answer has closed.
            RiftVerdict verdict = offer.Judge(_ticks.Now);
            switch (verdict.Decision)
            {
                case RiftDecision.Start:
                    start = offer;
                    _offers.SetOutLocked(offer);
                    reply = new RiftStatusSnapshot { Status = OpStatus.Ok, IsReply = true };
                    break;
                case RiftDecision.Over:
                    this.CancelRiftOfferLocked(offer, verdict.Reason);
                    reply = new RiftStatusSnapshot { Status = OpStatus.Ok, IsReply = true, Phase = RiftPhase.Ended, EndReason = verdict.Reason };
                    break;
                case RiftDecision.Wait:
                default:
                    reply = _telling.StatusLocked(offer, self) with { IsReply = true };
                    _telling.PushLocked(offer);
                    break;
            }
        }

        if (start is not null)
        {
            _ = _setOut.RunAsync(start);
        }

        return reply;
    }

    /// <summary>Counts the offers down, one world tick at a time.</summary>
    public void Step()
    {
        if (!_attendance.HasParties)
        {
            return;
        }

        List<RiftOffer>? starting = null;
        lock (_offers.Gate)
        {
            if (_offers.CountLocked == 0)
            {
                return;
            }

            for (int i = _offers.CountLocked - 1; i >= 0; i--)
            {
                RiftOffer offer = _offers[i];
                if (!_attendance.PartyExists(offer.PartyId))
                {
                    offer.CallOff(RiftEndReason.PartyDisbanded);
                }
                else if (_doors.IsClosed)
                {
                    // A closing server sends no party in; one already setting out goes on.
                    offer.CallOff(RiftEndReason.Cancelled);
                }
                else if (!_attendance.TryGetParty(offer.LeaderId, out long leaderParty) || leaderParty != offer.PartyId)
                {
                    offer.CallOff(RiftEndReason.Cancelled);
                }
                else
                {
                    this.LookForMembersLocked(offer);
                }

                RiftVerdict verdict = offer.Judge(_ticks.Now);
                switch (verdict.Decision)
                {
                    case RiftDecision.Start:
                        _offers.SetOutLocked(offer);
                        (starting ??= []).Add(offer);
                        break;
                    case RiftDecision.Over:
                        this.CancelRiftOfferLocked(offer, verdict.Reason);
                        break;
                    case RiftDecision.Wait:
                    default:
                        _telling.PushLocked(offer);
                        break;
                }
            }
        }

        for (int i = 0; starting is not null && i < starting.Count; i++)
        {
            _ = _setOut.RunAsync(starting[i]);
        }
    }

    // A member who reconnected, left Skyhaven or left the party has to agree again.
    private void LookForMembersLocked(RiftOffer offer)
    {
        for (int i = 0; i < offer.Count; i++)
        {
            RiftCandidate member = offer[i];
            ulong connection = _attendance.ConnectionOf(member.CharacterId, offer.PartyId);
            if (member.ConnectionId != 0UL && connection == 0UL)
            {
                // Still online somewhere (left the party or Skyhaven): their window must not stay open.
                _telling.Closed(member.ConnectionId);
            }

            offer.Seen(member.CharacterId, connection);
        }
    }

    private void CancelRiftOfferLocked(RiftOffer offer, RiftEndReason reason)
    {
        _offers.RemoveLocked(offer);
        _telling.End(offer, reason);
    }
}
