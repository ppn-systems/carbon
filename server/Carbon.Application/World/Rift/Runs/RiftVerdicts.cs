// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Lifecycle;
using Carbon.Application.World.Core.Time;
using Carbon.Application.World.Rift.Offers;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Items.Rift;

namespace Carbon.Application.World.Rift.Runs;

/// <summary>
/// What calls a waiting offer off, and what happens to an offer once it is judged. Every member is called under the lock
/// of the offers.
/// </summary>
internal sealed class RiftVerdicts(
    RiftOffers offers,
    RiftAttendance attendance,
    RiftTelling telling,
    ShutdownDoors doors,
    WorldTicks ticks)
{
    /// <summary>
    /// Calls the offer off if the server is closing; a party's also if the party is gone or its leader left it, one's own
    /// also if they joined a party (ADR-189 D4).
    /// </summary>
    /// <returns>Whether it did apply.</returns>
    public bool CallOffLocked(RiftOffer offer)
    {
        if (this.ReasonToCallOff(offer) is not { } reason)
        {
            return false;
        }

        offer.CallOff(reason);
        return true;
    }

    /// <summary>
    /// Judges the offer. One that is over is ended and one that starts joins those setting out; the caller then runs it
    /// outside the lock. One that waits is left as it is.
    /// </summary>
    public RiftVerdict CarryOutLocked(RiftOffer offer)
    {
        RiftVerdict verdict = offer.Judge(ticks.Now);
        switch (verdict.Decision)
        {
            case RiftDecision.Start:
                offers.SetOutLocked(offer);
                break;
            case RiftDecision.Over:
                offers.RemoveLocked(offer);
                telling.End(offer, verdict.Reason);
                break;
            case RiftDecision.Wait:
            default:
                break;
        }

        return verdict;
    }

    private RiftEndReason? ReasonToCallOff(RiftOffer offer)
    {
        // A closing server sends nobody in (one already setting out goes on).
        if (!offer.Group.TryGetParty(out long partyId))
        {
            bool joined = RiftGroup.HasJoinedAParty(offer.PartyAtOpening, attendance.PartyOf(offer.LeaderId));
            return doors.IsClosed || joined ? RiftEndReason.Cancelled : null;
        }

        if (!attendance.PartyExists(partyId))
        {
            return RiftEndReason.PartyDisbanded;
        }

        // A party's offer ends with its leader's party.
        return doors.IsClosed || attendance.PartyOf(offer.LeaderId) != partyId ? RiftEndReason.Cancelled : null;
    }
}
