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
    private readonly TileGround _ground;

    internal TreeTending(
        Lock gate,
        ChunkDeltaStore deltas,
        ChunkStreamer streamer,
        TakenGround taken,
        TileGround ground)
    {
        _gate = gate;
        _deltas = deltas;
        _streamer = streamer;
        _taken = taken;
        _ground = ground;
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
    /// Gets what planting a sapling on a world tile would answer, changing and loading nothing: of a chunk that is not
    /// loaded it knows the ground as generated and no prop.
    /// </summary>
    /// <param name="worldTileX">World tile X.</param>
    /// <param name="worldTileY">World tile Y.</param>
    /// <returns>What <see cref="TryPlantTree"/> would answer.</returns>
    public PlantOutcome Judge(int worldTileX, int worldTileY)
    {
        ChunkTile at = ChunkTile.Of(worldTileX, worldTileY);
        lock (_gate)
        {
            return this.JudgeLocked(worldTileX, worldTileY, in at, out _);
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
            PlantOutcome judged = this.JudgeLocked(worldTileX, worldTileY, in at, out PropRule tree);
            if (judged != PlantOutcome.Planted)
            {
                return judged;
            }

            PropDestructibility sapling = rules.Trees.StateOf(tree.Type, TreeGrowthStage.Sapling);
            ulong growsAt = currentTick + rules.Trees.StageTicks(TreeGrowthStage.Sapling, tickRate);
            ChunkDelta delta = _deltas.GetOrAdd(cx, cy);
            if (index >= 0)
            {
                MapProp existing = chunk.Props[index];
                sapling = rules.Trees.StateOf(existing.Type, TreeGrowthStage.Sapling);
                planted = existing with { Destructibility = sapling, GrowthStage = TreeGrowthStage.Sapling };
                chunk.Props.Set(index, planted);
            }
            else
            {
                planted = BiomePropTables.CreatePlantedTree(tree.Type, lx, ly, worldTileX, worldTileY, _ground.TileSize) with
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

    private PlantOutcome JudgeLocked(int worldTileX, int worldTileY, in ChunkTile at, out PropRule tree)
    {
        MapTile tile = _ground.PeekTile(worldTileX, worldTileY);
        // Water biomes grow no trees, so the biome check also refuses water.
        if (!BiomePropTables.TryGetPlantedTree(tile.Biome, out tree) || tile.IsSolid)
        {
            return PlantOutcome.UnsuitableGround;
        }

        if (_taken.IsTaken(worldTileX, worldTileY))
        {
            return PlantOutcome.Occupied;
        }

        (int cx, int cy, int lx, int ly) = at;
        if (!_streamer.TryGet(cx, cy, out Chunk2D? chunk) || chunk is null)
        {
            return PlantOutcome.Planted;
        }

        int index = chunk.Props.FindIndexAt(lx, ly);
        if (index < 0)
        {
            return PlantOutcome.Planted;
        }

        MapProp existing = chunk.Props[index];
        // A tree cleared at a growing stage (a dug-up stump, a cut sapling or young tree) left the tile free.
        bool cleared = MapProp.IsTree(existing.Type) && existing.Destructibility.IsDestroyed && existing.GrowthStage != TreeGrowthStage.Mature;
        return cleared ? PlantOutcome.Planted : PlantOutcome.Occupied;
    }
}
