// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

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
    RiftVerdicts verdicts)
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
                if (!verdicts.CallOffLocked(offer))
                {
                    this.LookForMembersLocked(offer);
                }

                switch (verdicts.CarryOutLocked(offer).Decision)
                {
                    case RiftDecision.Start:
                        (starting ??= []).Add(offer);
                        break;
                    case RiftDecision.Wait:
                        telling.PushLocked(offer);
                        break;
                    case RiftDecision.Over:
                    default:
                        break;
                }
            }
        }

        for (int i = 0; starting is not null && i < starting.Count; i++)
        {
            _ = setOut.RunAsync(starting[i]);
        }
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
