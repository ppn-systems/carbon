// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;

namespace Carbon.Maps.Streaming.PropEditing;

/// <summary>Takes over the server's word on the state of a prop, as a client is told it, and records it.</summary>
internal sealed class PropStateReceiver
{
    private readonly Lock _gate;
    private readonly ChunkDeltaStore _deltas;
    private readonly ChunkStreamer _streamer;
    private readonly float _tileSize;

    public PropStateReceiver(
        Lock gate,
        ChunkDeltaStore deltas,
        ChunkStreamer streamer,
        float tileSize)
    {
        _gate = gate;
        _deltas = deltas;
        _streamer = streamer;
        _tileSize = tileSize;
    }

    public bool TrySetPropStateAt(
        int worldTileX,
        int worldTileY,
        float currentDurability,
        bool isDestroyed,
        TreeGrowthStage stage,
        out MapProp previous,
        out MapProp updated)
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
            if (index < 0)
            {
                if (isDestroyed ||
                    !float.IsFinite(currentDurability) ||
                    currentDurability <= 0f ||
                    stage == TreeGrowthStage.Stump ||
                    !BiomePropTables.TryGetPlantedTree(chunk.GetTile(lx, ly).Biome, out PropRule tree))
                {
                    previous = default;
                    updated = default;
                    return false;
                }

                float spawnMaxDur = stage == TreeGrowthStage.Mature
                    ? MathF.Max(MapProp.BaselineDestructibility(tree.Type).MaxDurability, MathF.Max(1f, currentDurability))
                    : MathF.Max(1f, currentDurability);
                PropDestructibility spawnBasis = stage == TreeGrowthStage.Sapling
                    ? PropDestructibility.Create(spawnMaxDur, 0)
                    : MapProp.BaselineDestructibility(tree.Type) with { MaxDurability = spawnMaxDur };
                float spawnClamped = Math.Clamp(currentDurability, 0f, spawnMaxDur);
                PropDestructibility spawnState = spawnBasis with
                {
                    CurrentDurability = spawnClamped,
                    IsDestroyed = false,
                };
                updated = BiomePropTables.CreatePlantedTree(tree.Type, lx, ly, worldTileX, worldTileY, _tileSize) with
                {
                    Destructibility = spawnState,
                    GrowthStage = stage,
                };
                previous = default;
                chunk.AddProp(updated);
                ChunkDelta createdDelta = _deltas.GetOrAdd(cx, cy);
                createdDelta.Props.SetPlanted(lx, ly, tree.Type);
                createdDelta.Props.SetPropState(lx, ly, spawnState, 0UL, stage == TreeGrowthStage.Mature ? default : new TreeGrowth(stage, tree.Type));
                return true;
            }

            previous = chunk.Props[index];
            updated = previous.WithRemaining(currentDurability, isDestroyed, stage);
            chunk.SetProp(index, updated);
            _deltas.GetOrAdd(cx, cy).Props.SetPropState(
                lx, ly, updated.Destructibility, 0UL, stage == TreeGrowthStage.Mature ? default : new TreeGrowth(stage, previous.Type));
            return true;
        }
    }
}
