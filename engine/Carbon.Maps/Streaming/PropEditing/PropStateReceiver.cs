// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;

namespace Carbon.Maps.Streaming.PropEditing;

/// <summary>Takes over the server's word on the state of a prop, as a client is told it, and records it.</summary>
public sealed class PropStateReceiver
{
    private readonly Lock _gate;
    private readonly ChunkDeltaStore _deltas;
    private readonly ChunkStreamer _streamer;
    private readonly float _tileSize;

    internal PropStateReceiver(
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

    /// <summary>
    /// Synchronizes an authoritative prop state at a world tile on the client, including its tree growth stage (ADR-040).
    /// A stage change resets the durability scale to the new stage's durability.
    /// </summary>
    /// <param name="worldTileX">World tile X.</param>
    /// <param name="worldTileY">World tile Y.</param>
    /// <param name="currentDurability">Authoritative remaining durability.</param>
    /// <param name="isDestroyed">Whether the prop is destroyed.</param>
    /// <param name="stage">The tree growth stage (mature for every other prop).</param>
    /// <param name="previous">Prop snapshot prior to applying this state update.</param>
    /// <param name="updated">Updated prop snapshot.</param>
    /// <returns><see langword="true"/> if a matching prop exists on the tile; otherwise <see langword="false"/>.</returns>
    public bool TrySetPropStateAt(
        int worldTileX,
        int worldTileY,
        float currentDurability,
        bool isDestroyed,
        TreeGrowthStage stage,
        out MapProp previous,
        out MapProp updated)
    {
        ChunkTile at = ChunkTile.Of(worldTileX, worldTileY);
        (int cx, int cy, int lx, int ly) = at;

        lock (_gate)
        {
            int index = _streamer.FindPropLocked(in at, out Chunk2D chunk);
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
                chunk.Props.Add(updated);
                ChunkDelta createdDelta = _deltas.GetOrAdd(cx, cy);
                createdDelta.Props.SetPlanted(lx, ly, tree.Type);
                createdDelta.Props.SetPropState(lx, ly, spawnState, 0UL, stage == TreeGrowthStage.Mature ? default : new TreeGrowth(stage, tree.Type));
                return true;
            }

            previous = chunk.Props[index];
            updated = previous.WithRemaining(currentDurability, isDestroyed, stage);
            chunk.Props.Set(index, updated);
            _deltas.GetOrAdd(cx, cy).Props.SetPropState(
                lx, ly, updated.Destructibility, 0UL, stage == TreeGrowthStage.Mature ? default : new TreeGrowth(stage, previous.Type));
            return true;
        }
    }
}
