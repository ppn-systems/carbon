// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;

namespace Carbon.Maps.Streaming.PropEditing;

/// <summary>Strikes a natural prop and records what is left of it.</summary>
internal sealed class PropStrikes
{
    private readonly Lock _gate;
    private readonly ChunkDeltaStore _deltas;
    private readonly ChunkStreamer _streamer;

    public PropStrikes(
        Lock gate,
        ChunkDeltaStore deltas,
        ChunkStreamer streamer)
    {
        _gate = gate;
        _deltas = deltas;
        _streamer = streamer;
    }

    public bool TryDamagePropAt(
        int worldTileX,
        int worldTileY,
        float damage,
        byte toolHarvestTier,
        ulong respawnAtTick,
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
            chunk.SetProp(index, updated);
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
