// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;

namespace Carbon.Maps.Streaming.PropEditing;

/// <summary>Plants trees and sets their growth stage, and records it (ADR-040 D1).</summary>
public sealed class TreeTending
{
    private readonly Lock _gate;
    private readonly ChunkDeltaStore _deltas;
    private readonly ChunkStreamer _streamer;
    private readonly TakenGround _taken;
    private readonly float _tileSize;

    internal TreeTending(
        Lock gate,
        ChunkDeltaStore deltas,
        ChunkStreamer streamer,
        TakenGround taken,
        float tileSize)
    {
        _gate = gate;
        _deltas = deltas;
        _streamer = streamer;
        _taken = taken;
        _tileSize = tileSize;
    }

    /// <summary>
    /// Sets the tree on a world tile to a growth stage (ADR-040 D1): a felled tree becomes a stump, and a dug-up stump is
    /// destroyed for good. Records it in the chunk delta with the tick it grows into the next stage.
    /// </summary>
    /// <param name="worldTileX">World tile X.</param>
    /// <param name="worldTileY">World tile Y.</param>
    /// <param name="stage">The stage.</param>
    /// <param name="state">The prop state at that stage (destroyed for a dug-up stump).</param>
    /// <param name="nextStageTick">The tick it grows into the next stage (0 = never).</param>
    /// <param name="updated">The prop after the change.</param>
    /// <returns><see langword="true"/> when a tree stands on the tile.</returns>
    public bool TrySetTreeStageAt(int worldTileX, int worldTileY, TreeGrowthStage stage, PropDestructibility state, ulong nextStageTick, out MapProp updated)
    {
        ChunkTile at = ChunkTile.Of(worldTileX, worldTileY);
        (int cx, int cy, int lx, int ly) = at;
        lock (_gate)
        {
            int index = _streamer.FindPropLocked(in at, out Chunk2D chunk);
            if (index < 0 || !MapProp.IsTree(chunk.Props[index].Type))
            {
                updated = default;
                return false;
            }

            updated = chunk.Props[index] with { Destructibility = state, GrowthStage = stage };
            chunk.Props.Set(index, updated);
            _deltas.GetOrAdd(cx, cy).Props.SetPropState(lx, ly, state, nextStageTick, new TreeGrowth(stage, updated.Type));
            return true;
        }
    }

    /// <summary>
    /// Plants a sapling on a world tile (ADR-040 D1): natural ground (no water, rock, road or bridge) in a biome that grows
    /// trees, with no structure, construction site or other prop on it. A cleared tree's tile (a dug-up stump, a cut sapling
    /// or young tree) can be planted again. The
    /// sapling grows into the biome's tree (a dug-up stump's tile: the tree it was) on the rules' stage times.
    /// </summary>
    /// <param name="worldTileX">World tile X.</param>
    /// <param name="worldTileY">World tile Y.</param>
    /// <param name="rules">Regrowth rules (the sapling stage's durability and time).</param>
    /// <param name="currentTick">Current simulation tick.</param>
    /// <param name="tickRate">World ticks per second.</param>
    /// <param name="planted">The sapling prop, when planted.</param>
    /// <returns>The outcome.</returns>
    public PlantOutcome TryPlantTree(int worldTileX, int worldTileY, PropRegrowthRules rules, ulong currentTick, int tickRate, out MapProp planted)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ChunkTile at = ChunkTile.Of(worldTileX, worldTileY);
        (int cx, int cy, int lx, int ly) = at;
        lock (_gate)
        {
            int index = _streamer.FindPropLocked(in at, out Chunk2D chunk);
            planted = default;
            MapTile tile = chunk.GetTile(lx, ly);
            // Water biomes grow no trees, so the biome check also refuses water.
            if (tile.IsSolid ||
                !BiomePropTables.TryGetPlantedTree(tile.Biome, out PropRule tree))
            {
                return PlantOutcome.UnsuitableGround;
            }

            if (_taken.IsTaken(worldTileX, worldTileY))
            {
                return PlantOutcome.Occupied;
            }

            PropDestructibility sapling = rules.Trees.StateOf(tree.Type, TreeGrowthStage.Sapling);
            ulong growsAt = currentTick + rules.Trees.StageTicks(TreeGrowthStage.Sapling, tickRate);
            ChunkDelta delta = _deltas.GetOrAdd(cx, cy);
            if (index >= 0)
            {
                MapProp existing = chunk.Props[index];
                // A tree cleared at a growing stage (a dug-up stump, a cut sapling or young tree) left the tile free.
                bool cleared = MapProp.IsTree(existing.Type) && existing.Destructibility.IsDestroyed && existing.GrowthStage != TreeGrowthStage.Mature;
                if (!cleared)
                {
                    return PlantOutcome.Occupied;
                }

                sapling = rules.Trees.StateOf(existing.Type, TreeGrowthStage.Sapling);
                planted = existing with { Destructibility = sapling, GrowthStage = TreeGrowthStage.Sapling };
                chunk.Props.Set(index, planted);
            }
            else
            {
                planted = BiomePropTables.CreatePlantedTree(tree.Type, lx, ly, worldTileX, worldTileY, _tileSize) with
                {
                    Destructibility = sapling,
                    GrowthStage = TreeGrowthStage.Sapling,
                };
                chunk.Props.Add(planted);
                delta.Props.SetPlanted(lx, ly, tree.Type);
            }

            delta.Props.SetPropState(lx, ly, sapling, growsAt, new TreeGrowth(TreeGrowthStage.Sapling, planted.Type));
            return PlantOutcome.Planted;
        }
    }
}
