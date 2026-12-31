// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Application.World.Arenas;
using Carbon.Application.World.Rift.Runs;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Items.Rift;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.Rift.Offers;

/// <summary>
/// A group setting out: who goes, the reserved zone, the journeys, then the start of the run or its end. Call outside the
/// lock of the offers and every world lock.
/// </summary>
internal sealed class RiftSetOut(
    RiftOffers offers,
    RiftAttendance attendance,
    IRiftSeats seats,
    ArenaEntry entry,
    RiftTelling telling,
    ILogger? logger)
{
    /// <summary>Takes those who agreed into a rift. The offer is already among those setting out.</summary>
    public async Task RunAsync(RiftOffer offer)
    {
        List<Guid> arrived = new(RiftRules.MaxMembers);
        try
        {
            List<(Guid Id, string Name)> going = new(RiftRules.MaxMembers);
            List<ulong> connections = new(RiftRules.MaxMembers);
            for (int i = 0; i < offer.Count; i++)
            {
                RiftCandidate member = offer[i];
                if (going.Count < RiftRules.MaxMembers && attendance.CanBeTaken(member.CharacterId, offer.Group, member.AgreedOn))
                {
                    going.Add((member.CharacterId, member.Name));
                    connections.Add(member.AgreedOn);
                }
            }

            Vector2[] entries = [];
            bool tooFew = going.Count < RiftRules.AgreedNeeded(offer.Count);
            int zone = tooFew
                ? -1
                : seats.TryReserveRift(offer.Group, offer.Tier, offer.First, offer.Second, going, out entries);
            if (zone < 0)
            {
                telling.End(offer, tooFew ? RiftEndReason.Cancelled : RiftEndReason.Full);
                return;
            }

            try
            {
                for (int i = 0; i < going.Count; i++)
                {
                    if (await entry.TryEnterAsync(connections[i], entries[i]).ConfigureAwait(false))
                    {
                        arrived.Add(going[i].Id);
                    }
                }
            }
            finally
            {
                seats.BeginRift(zone, offer.Group, arrived);
            }

            // Those offered who did not arrive see the offer closed.
            telling.End(offer, RiftEndReason.Cancelled, arrived);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Nobody awaits a start: whoever is not in the rift learns here that the offer is over.
            logger?.LogError(ex, "Starting a rift for {Group} failed.", offer.Group);
            telling.End(offer, RiftEndReason.Cancelled, arrived.Count == 0 ? null : arrived);
        }
        finally
        {
            offers.SetOutDone(offer.Group);
        }
    }
}
