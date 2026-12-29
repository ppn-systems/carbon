// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Storage;
using Carbon.Economy.Treasure;
using Carbon.Maps.Building.Storage;

namespace Carbon.Application.World.SeaPlaces;

/// <summary>
/// What the fall of the last guard does to the chest (ADR-211 D4, D5): an empty one is filled and its gold thrown out;
/// one with something left is let alone. Either way the time of the fall is written on it. Call under the world lock.
/// </summary>
internal sealed class SeaChestFill(
    SeaChestRoll roll,
    SeaGoldBurst burst,
    ChestContents chests,
    WorldPersistenceFlusher flusher,
    IWorldClock clock,
    TimeProvider time,
    float tileSize)
{
    public void Cleared(SeaPlace place, SeaPlaceEntry settings)
    {
        (int x, int y) = place.Sites.ChestTile(place.Site);
        long now = time.GetUtcNow().ToUnixTimeMilliseconds();
        flusher.MarkTileDirty(x, y);
        Span<StoredItemSlot> held = stackalloc StoredItemSlot[SeaChestRoll.MaxStacks];
        if (!chests.CanFill(x, y) || !roll.TryRoll(place, x, y, clock.CurrentTick, held, out int count, out long gold))
        {
            chests.StampLocked(x, y, now);
            return;
        }

        chests.SeedLootIfEmptyLocked(x, y, held[..count], now);
        chests.StampLocked(x, y, now);
        burst.Pay(gold, new Vector2((x + 0.5f) * tileSize, (y + 0.5f) * tileSize), settings);
    }
}
