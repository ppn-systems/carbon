// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World;
using Carbon.Contracts.Items;
using Carbon.Application.World.Hosting;

namespace Carbon.Application.World.Rift;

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
    /// <summary>Calls the offer off if its party is gone, its leader left it or the server is closing.</summary>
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
        if (!attendance.PartyExists(offer.PartyId))
        {
            return RiftEndReason.PartyDisbanded;
        }

        // A closing server sends no party in (one already setting out goes on), and an offer ends with its leader's party.
        bool leaderLeft = !attendance.TryGetParty(offer.LeaderId, out long partyId) || partyId != offer.PartyId;
        return doors.IsClosed || leaderLeft ? RiftEndReason.Cancelled : null;
    }
}
