// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Construction;
using Carbon.Application.World.Storage;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks.Outposts;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Outposts;

/// <summary>
/// The old chest a fallen place gives up (ADR-205 D9): put where it was hidden and filled once, its gold shared among
/// those who fought. Call under the world lock.
/// </summary>
internal sealed class OutpostSpoils(
    OutpostChestRoll roll,
    OutpostGoldShare share,
    ChunkWorld2D chunkWorld,
    ChestContents chests,
    TimeProvider time,
    float tileSize)
{
    /// <summary>Gets or sets who saves and shows the chest; set when the world's building is put together.</summary>
    public PieceChanges? Changes { get; set; }

    /// <summary>Brings the chest of the place to light. Called once, by the fall.</summary>
    public void Uncover(OutpostPlace place)
    {
        OutpostSite site = place.Site;
        if (!OutpostRuin.TryUncoverChest(chunkWorld, in site, out int x, out int y))
        {
            return;
        }

        this.Changes?.Mended(x, y);
        Span<StoredItemSlot> held = stackalloc StoredItemSlot[OutpostChestRoll.MostStacks];
        if (!roll.TryRoll(place, x, y, held, out int count, out long gold))
        {
            return;
        }

        chests.SeedLootIfEmptyLocked(x, y, held[..count], time.GetUtcNow().ToUnixTimeMilliseconds(), Openers(place));
        share.Pay(place, gold, TileSpace.Middle(x, y, tileSize));
    }

    private static ulong[] Openers(OutpostPlace place)
    {
        ulong[] openers = new ulong[Math.Min(place.Fighters.Count, byte.MaxValue)];
        int at = 0;
        foreach (Guid fighter in place.Fighters)
        {
            if (at == openers.Length)
            {
                break;
            }

            openers[at++] = StructureOwners.OwnerIdOf(fighter);
        }

        return openers;
    }
}
