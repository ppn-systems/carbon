// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Core;
using Carbon.Application.World.Hosting;
using Carbon.Economy.Chests;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Settlements.Buildings;
using Carbon.Primitives.Random;

namespace Carbon.Application.World.Storage;

/// <summary>Fills the chests of villages and shrines with themed random loot (ADR-072). Call under the world lock.</summary>
internal sealed class VillageChestStock(ChestContents contents, WorldTables tables, IGameplayEntropy entropy, IWorldClock clock)
{
    private readonly ChestContents _contents = contents ?? throw new ArgumentNullException(nameof(contents));
    private readonly WorldTables _tables = tables ?? throw new ArgumentNullException(nameof(tables));
    private readonly IGameplayEntropy _entropy = entropy ?? throw new ArgumentNullException(nameof(entropy));
    private readonly IWorldClock _clock = clock ?? throw new ArgumentNullException(nameof(clock));

    /// <summary>
    /// Populates a newly materialized village or shrine chest once, subject to per-village chest caps and role
    /// probabilities. A stocked chest stays as it is.
    /// </summary>
    /// <returns><see langword="true"/> if loot was placed into the chest.</returns>
    public bool SeedLocked(int tileX, int tileY, VillageBuildingRole role, int siteX, int siteY, int alreadySeededInSite)
    {
        if (!_contents.CanFill(tileX, tileY) ||
            _tables.VillageChests is not { } table ||
            !VillageChestLootRoller.TryRollForSite(
                table,
                role,
                tileX,
                tileY,
                siteX,
                siteY,
                alreadySeededInSite,
                _tables.ItemRules,
                _entropy.KeyAt(_clock.CurrentTick),
                out ChestState rolled))
        {
            return false;
        }

        _contents.Fill(tileX, tileY, rolled);
        return true;
    }
}
