// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Application.World.Rift.Runs;

namespace Carbon.Application.World.Rift.Offers;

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
    // The offers for one and where their character is, read before the lock: it takes Skyhaven's lock.
    private readonly List<(RiftOffer Offer, ulong Connection)> _alone = [];

    /// <summary>Steps the offers, one world tick at a time.</summary>
    public void Step()
    {
        if (!attendance.HasParties)
        {
            return;
        }

        if (!this.FindThoseAlone())
        {
            return;
        }

        List<RiftOffer>? starting = null;
        lock (offers.Gate)
        {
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

    // Whether any offer waits; the characters of those for one are found while the offers are not locked.
    private bool FindThoseAlone()
    {
        _alone.Clear();
        lock (offers.Gate)
        {
            if (offers.CountLocked == 0)
            {
                return false;
            }

            for (int i = 0; i < offers.CountLocked; i++)
            {
                if (offers[i].Group.IsOfOne)
                {
                    _alone.Add((offers[i], 0UL));
                }
            }
        }

        for (int i = 0; i < _alone.Count; i++)
        {
            _alone[i] = (_alone[i].Offer, attendance.ConnectionInSkyhaven(_alone[i].Offer.LeaderId));
        }

        return true;
    }

    // A member who reconnected, left Skyhaven or left the party has to agree again.
    private void LookForMembersLocked(RiftOffer offer)
    {
        for (int i = 0; i < offer.Count; i++)
        {
            RiftCandidate member = offer[i];
            ulong connection;
            if (offer.Group.TryGetParty(out long partyId))
            {
                connection = attendance.ConnectionOf(member.CharacterId, partyId);
            }
            else if (this.ConnectionOfTheOneAlone(offer) is { } found)
            {
                connection = found;
            }
            else
            {
                continue; // Offered since the lookup: the next tick sees it.
            }

            if (member.ConnectionId != 0UL && connection == 0UL)
            {
                // Still online somewhere (left the party or Skyhaven): their window must not stay open.
                telling.Closed(member.ConnectionId);
            }

            offer.Seen(member.CharacterId, connection);
        }
    }

    private ulong? ConnectionOfTheOneAlone(RiftOffer offer)
    {
        foreach ((RiftOffer alone, ulong connection) in _alone)
        {
            if (ReferenceEquals(alone, offer))
            {
                return connection;
            }
        }

        return null;
    }
}
