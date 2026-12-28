// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Caverns.Motherlodes;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Props;

/// <summary>
/// The trees and the motherlode of the debug screenshots. No scene marks a chunk for the save nor tells anybody. Call under the world lock.
/// </summary>
internal sealed class PropDebugScenes(ChunkWorld2D chunkWorld, TreeGround ground)
{
    /// <summary>
    /// <c>CARBON_DEBUG_TREE_STAGES</c>: the trees nearest the spawn, out to 14 tiles, start at stump, sapling, young and
    /// mature in turn, and never grow on, so every stage is in view.
    /// </summary>
    public int StageTreesAroundLocked(int spawnX, int spawnY)
    {
        List<(int Distance, int X, int Y, MapPropKind Type)> trees = [];
        for (int dy = -14; dy <= 14; dy++)
        {
            for (int dx = -14; dx <= 14; dx++)
            {
                if (chunkWorld.Props.TryGetPropAt(spawnX + dx, spawnY + dy, out MapProp prop) && MapProp.IsTree(prop.Type) && !prop.Destructibility.IsDestroyed)
                {
                    trees.Add(((dx * dx) + (dy * dy), spawnX + dx, spawnY + dy, prop.Type));
                }
            }
        }

        trees.Sort((a, b) => a.Distance.CompareTo(b.Distance));
        ReadOnlySpan<TreeGrowthStage> cycle = [TreeGrowthStage.Stump, TreeGrowthStage.Sapling, TreeGrowthStage.Young, TreeGrowthStage.Mature];
        int staged = 0;
        for (int i = 0; i < trees.Count; i++)
        {
            TreeGrowthStage stage = cycle[i % cycle.Length];
            if (stage != TreeGrowthStage.Mature && ground.TryHoldAt(trees[i].X, trees[i].Y, trees[i].Type, stage))
            {
                staged++;
            }
        }

        return staged;
    }

    /// <summary>
    /// <c>CARBON_DEBUG_LODE_STAGE</c>: the motherlode within 24 tiles of the spawn starts with that many stages broken.
    /// </summary>
    /// <returns>Whether there was one.</returns>
    public bool BreakLodeLocked(int spawnX, int spawnY, int stages)
    {
        for (int dy = -24; dy <= 24; dy++)
        {
            for (int dx = -24; dx <= 24; dx++)
            {
                if (chunkWorld.Props.TryGetPropAt(spawnX + dx, spawnY + dy, out MapProp prop) && prop.Type == MapPropKind.Motherlode)
                {
                    float damage = prop.Destructibility.MaxDurability * Math.Min(stages, MotherlodeStages.Count) / MotherlodeStages.Count;
                    return chunkWorld.PropEdits.Strikes.TryDamagePropAt(spawnX + dx, spawnY + dy, damage, byte.MaxValue, 0UL, out _);
                }
            }
        }

        return false;
    }

    /// <summary>
    /// <c>CARBON_DEBUG_PLANTED_GROVE</c>: saplings planted on every other tile of a 7 × 3 patch south of the spawn, every
    /// second one grown to a young tree, through the same rules as a player planting them.
    /// </summary>
    public int PlantGroveLocked(int spawnX, int spawnY)
    {
        int planted = 0;
        for (int dy = 3; dy <= 7; dy += 2)
        {
            for (int dx = -6; dx <= 6; dx += 2)
            {
                int x = spawnX + dx;
                int y = spawnY + dy;
                if (ground.TryPlant(x, y, out MapProp sapling) != PlantOutcome.Planted)
                {
                    continue;
                }

                if ((planted++ & 1) == 1)
                {
                    _ = ground.TryHoldAt(x, y, sapling.Type, TreeGrowthStage.Young);
                }
            }
        }

        return planted;
    }
}
