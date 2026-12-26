// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;

namespace Carbon.Maps.Streaming.PropEditing;

/// <summary>Strikes a natural prop and records what is left of it.</summary>
public sealed class PropStrikes
{
    private readonly Lock _gate;
    private readonly ChunkDeltaStore _deltas;
    private readonly ChunkStreamer _streamer;

    internal PropStrikes(
        Lock gate,
        ChunkDeltaStore deltas,
        ChunkStreamer streamer)
    {
        _gate = gate;
        _deltas = deltas;
        _streamer = streamer;
    }

    /// <summary>
    /// Applies damage to the natural prop anchored on a world tile when <paramref name="toolHarvestTier"/> meets or
    /// exceeds the prop's required harvest tier, optionally scheduling a respawn tick when destroyed.
    /// </summary>
    /// <param name="worldTileX">World tile X.</param>
    /// <param name="worldTileY">World tile Y.</param>
    /// <param name="damage">Damage amount.</param>
    /// <param name="toolHarvestTier">Harvest tier of the striking tool.</param>
    /// <param name="respawnAtTick">Tick when destroyed resource regrows (0 = does not auto-respawn).</param>
    /// <param name="updated">The prop after damage, or the unchanged prop if indestructible or tool tier is insufficient.</param>
    /// <returns><c>true</c> when a prop exists and damage was applied; otherwise <c>false</c>.</returns>
    public bool TryDamagePropAt(
        int worldTileX,
        int worldTileY,
        float damage,
        byte toolHarvestTier,
        ulong respawnAtTick,
        out MapProp updated)
    {
        ChunkTile tile = ChunkTile.Of(worldTileX, worldTileY);
        (int cx, int cy, int lx, int ly) = tile;

        lock (_gate)
        {
            int index = _streamer.FindPropLocked(in tile, out Chunk2D chunk);
            if (index < 0)
            {
                updated = default;
                return false;
            }

            MapProp current = chunk.Props[index];
            if (!current.Destructibility.IsDestructible || toolHarvestTier < current.Destructibility.HarvestTier)
            {
                updated = current;
                return false;
            }

            updated = current with { Destructibility = current.Destructibility.ApplyDamage(damage) };
            chunk.Props.Set(index, updated);
            ChunkDelta delta = _deltas.GetOrAdd(cx, cy);
            TreeGrowth growth = delta.Props.GrowthAt(ChunkDelta.ToLocalIndex(lx, ly));
            ulong at = respawnAtTick;
            if (growth.Stage != TreeGrowthStage.Mature && !updated.Destructibility.IsDestroyed && delta.Props.TryGetRespawnTick(lx, ly, out ulong growsAt))
            {
                // A damaged stump or young tree keeps growing on schedule (ADR-040 D1).
                at = growsAt;
            }

            delta.Props.SetPropState(lx, ly, updated.Destructibility, at, growth);
            return true;
        }
    }
}
