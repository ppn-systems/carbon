// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Core;
using Carbon.Application.World.Storage;
using Carbon.Economy.Chests;
using Carbon.Maps.Building.Storage;
using Carbon.Primitives.Random;

namespace Carbon.Application.World.Caverns;

/// <summary>Puts one to three stacks into a miner's cache (ADR-194 D5). Called only under the world lock.</summary>
internal sealed class MinerCacheFill(
    WorldTables tables, TimeProvider time, ChestContents chests, IGameplayEntropy entropy, IWorldClock clock, MineStrength strength)
{
    public void SeedLocked(int tileX, int tileY)
    {
        if (tables.Treasure?.MineLoot is not { } bands)
        {
            return;
        }

        (int tier, double tiles) = strength.At(tileX, tileY);
        long filledAt = time.GetUtcNow().ToUnixTimeMilliseconds();
        Span<StoredItemSlot> loot = stackalloc StoredItemSlot[3];
        ChestFill fill = new(TileX: tileX, TileY: tileY, clock.CurrentTick, filledAt);
        int count = CavernChestLootRoller.Roll(entropy, bands.For(tier, tiles).Cache, GameplayDomain.CacheLoot, (1, 3), in fill, loot);
        if (count > 0)
        {
            chests.SeedLootIfEmptyLocked(tileX, tileY, loot[..count], filledAt);
        }
    }
}
