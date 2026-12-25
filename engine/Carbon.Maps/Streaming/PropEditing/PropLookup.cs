// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;

namespace Carbon.Maps.Streaming.PropEditing;

/// <summary>Reads of the natural prop on a tile.</summary>
internal sealed class PropLookup
{
    private readonly Lock _gate;
    private readonly ChunkStreamer _streamer;

    public PropLookup(
        Lock gate,
        ChunkStreamer streamer)
    {
        _gate = gate;
        _streamer = streamer;
    }

    public bool TryGetPropAt(int worldTileX, int worldTileY, out MapProp prop)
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
                prop = default;
                return false;
            }

            prop = chunk.Props[index];
            return true;
        }
    }

    public bool TryPeekPropAt(int worldTileX, int worldTileY, out MapProp prop)
    {
        if (!this.HasActivePropAt(worldTileX, worldTileY))
        {
            prop = default;
            return false;
        }

        int cx = Chunk2D.ToChunkCoord(worldTileX);
        int cy = Chunk2D.ToChunkCoord(worldTileY);
        int lx = Chunk2D.ToLocalCoord(worldTileX);
        int ly = Chunk2D.ToLocalCoord(worldTileY);

        lock (_gate)
        {
            if (!_streamer.TryGet(cx, cy, out Chunk2D? chunk) || chunk is null)
            {
                prop = default;
                return false;
            }

            int idx = chunk.FindPropIndexAt(lx, ly);
            if (idx < 0)
            {
                prop = default;
                return false;
            }

            MapProp candidate = chunk.Props[idx];
            if (candidate.Destructibility.IsDestroyed)
            {
                prop = default;
                return false;
            }

            prop = candidate;
            return true;
        }
    }

    public bool HasGrowingTreeAt(int worldTileX, int worldTileY) =>
        this.TryGetPropAt(worldTileX, worldTileY, out MapProp prop) &&
        !prop.Destructibility.IsDestroyed &&
        prop.GrowthStage is TreeGrowthStage.Stump or TreeGrowthStage.Sapling;

    public bool HasSolidPropAt(int worldTileX, int worldTileY)
    {
        int cx = Chunk2D.ToChunkCoord(worldTileX);
        int cy = Chunk2D.ToChunkCoord(worldTileY);
        if (!_streamer.TryGet(cx, cy, out Chunk2D? chunk) || chunk is null)
        {
            return false;
        }

        return chunk.HasSolidPropAt(Chunk2D.ToLocalCoord(worldTileX), Chunk2D.ToLocalCoord(worldTileY));
    }

    public bool HasActivePropAt(int worldTileX, int worldTileY)
    {
        int cx = Chunk2D.ToChunkCoord(worldTileX);
        int cy = Chunk2D.ToChunkCoord(worldTileY);
        if (!_streamer.TryGet(cx, cy, out Chunk2D? chunk) || chunk is null)
        {
            return false;
        }

        return chunk.HasActivePropAt(Chunk2D.ToLocalCoord(worldTileX), Chunk2D.ToLocalCoord(worldTileY));
    }
}
