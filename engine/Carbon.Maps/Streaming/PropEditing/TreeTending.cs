// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;

namespace Carbon.Maps.Streaming.PropEditing;

/// <summary>Plants trees and sets their growth stage, and records it (ADR-040 D1).</summary>
internal sealed class TreeTending
{
    private readonly Lock _gate;
    private readonly ChunkDeltaStore _deltas;
    private readonly ChunkStreamer _streamer;
    private readonly BuildingGrid _buildings;
    private readonly ConstructionLedger _construction;
    private readonly float _tileSize;

    public TreeTending(
        Lock gate,
        ChunkDeltaStore deltas,
        ChunkStreamer streamer,
        BuildingGrid buildings,
        ConstructionLedger construction,
        float tileSize)
    {
        _gate = gate;
        _deltas = deltas;
        _streamer = streamer;
        _buildings = buildings;
        _construction = construction;
        _tileSize = tileSize;
    }

    public bool TrySetTreeStageAt(int worldTileX, int worldTileY, TreeGrowthStage stage, PropDestructibility state, ulong nextStageTick, out MapProp updated)
    {
        int cx = Chunk2D.ToChunkCoord(worldTileX);
        int cy = Chunk2D.ToChunkCoord(worldTileY);
        int lx = Chunk2D.ToLocalCoord(worldTileX);
        int ly = Chunk2D.ToLocalCoord(worldTileY);
        lock (_gate)
        {
            // TS-6: looked up under the lock, which eviction and recycling also take, so it is the chunk of (cx, cy).
            Chunk2D chunk = _streamer.GetOrCreate(cx, cy);
            int index = chunk.FindPropIndexAt(lx, ly);
            if (index < 0 || !MapProp.IsTree(chunk.Props[index].Type))
            {
                updated = default;
                return false;
            }

            updated = chunk.Props[index] with { Destructibility = state, GrowthStage = stage };
            chunk.SetProp(index, updated);
            _deltas.GetOrAdd(cx, cy).Props.SetPropState(lx, ly, state, nextStageTick, new TreeGrowth(stage, updated.Type));
            return true;
        }
    }

    public PlantOutcome TryPlantTree(int worldTileX, int worldTileY, PropRegrowthRules rules, ulong currentTick, int tickRate, out MapProp planted)
    {
        ArgumentNullException.ThrowIfNull(rules);
        int cx = Chunk2D.ToChunkCoord(worldTileX);
        int cy = Chunk2D.ToChunkCoord(worldTileY);
        int lx = Chunk2D.ToLocalCoord(worldTileX);
        int ly = Chunk2D.ToLocalCoord(worldTileY);
        lock (_gate)
        {
            // TS-6: looked up under the lock, which eviction and recycling also take, so it is the chunk of (cx, cy).
            Chunk2D chunk = _streamer.GetOrCreate(cx, cy);
            planted = default;
            MapTile tile = chunk.GetTile(lx, ly);
            // Water biomes grow no trees, so the biome check also refuses water.
            if (tile.IsSolid ||
                !BiomePropTables.TryGetPlantedTree(tile.Biome, out PropRule tree))
            {
                return PlantOutcome.UnsuitableGround;
            }

            if ((_buildings.TryGetStructure(worldTileX, worldTileY, out StructureTile structure) && structure.IsOccupied) ||
                _construction.IsReserved(worldTileX, worldTileY))
            {
                return PlantOutcome.Occupied;
            }

            PropDestructibility sapling = rules.Trees.StateOf(tree.Type, TreeGrowthStage.Sapling);
            ulong growsAt = currentTick + rules.Trees.StageTicks(TreeGrowthStage.Sapling, tickRate);
            ChunkDelta delta = _deltas.GetOrAdd(cx, cy);
            int index = chunk.FindPropIndexAt(lx, ly);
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
                chunk.SetProp(index, planted);
            }
            else
            {
                planted = BiomePropTables.CreatePlantedTree(tree.Type, lx, ly, worldTileX, worldTileY, _tileSize) with
                {
                    Destructibility = sapling,
                    GrowthStage = TreeGrowthStage.Sapling,
                };
                chunk.AddProp(planted);
                delta.Props.SetPlanted(lx, ly, tree.Type);
            }

            delta.Props.SetPropState(lx, ly, sapling, growsAt, new TreeGrowth(TreeGrowthStage.Sapling, planted.Type));
            return PlantOutcome.Planted;
        }
    }
}
