// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Abstractions.World;
using Carbon.Application.World.Arenas;
using Carbon.Contracts.Items;

namespace Carbon.Application.World.Rift;

/// <summary>
/// One tick of the waiting offers: who is still there, what each offer comes to and who sets out. Takes the lock of the
/// offers; without an offer a tick costs one comparison under it.
/// </summary>
internal sealed class RiftOfferSteps(
    RiftOffers offers,
    RiftAttendance attendance,
    RiftTelling telling,
    RiftSetOut setOut,
    ShutdownDoors doors,
    ArenaTicks ticks)
{
    /// <summary>Steps the offers, one world tick at a time.</summary>
    public void Step()
    {
        if (!attendance.HasParties)
        {
            return;
        }

        List<RiftOffer>? starting = null;
        lock (offers.Gate)
        {
            if (offers.CountLocked == 0)
            {
                return;
            }

            for (int i = offers.CountLocked - 1; i >= 0; i--)
            {
                RiftOffer offer = offers[i];
                if (this.ReasonToCallOff(offer) is { } reason)
                {
                    offer.CallOff(reason);
                }
                else
                {
                    this.LookForMembersLocked(offer);
                }

                RiftVerdict verdict = offer.Judge(ticks.Now);
                switch (verdict.Decision)
                {
                    case RiftDecision.Start:
                        offers.SetOutLocked(offer);
                        (starting ??= []).Add(offer);
                        break;
                    case RiftDecision.Over:
                        offers.RemoveLocked(offer);
                        telling.End(offer, verdict.Reason);
                        break;
                    case RiftDecision.Wait:
                    default:
                        telling.PushLocked(offer);
                        break;
                }
            }
        }

        for (int i = 0; starting is not null && i < starting.Count; i++)
        {
            _ = setOut.RunAsync(starting[i]);
        }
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

    // A member who reconnected, left Skyhaven or left the party has to agree again.
    private void LookForMembersLocked(RiftOffer offer)
    {
        for (int i = 0; i < offer.Count; i++)
        {
            RiftCandidate member = offer[i];
            ulong connection = attendance.ConnectionOf(member.CharacterId, offer.PartyId);
            if (member.ConnectionId != 0UL && connection == 0UL)
            {
                // Still online somewhere (left the party or Skyhaven): their window must not stay open.
                telling.Closed(member.ConnectionId);
            }

            offer.Seen(member.CharacterId, connection);
        }
    }
}
