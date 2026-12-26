// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;

namespace Carbon.Maps.Streaming.PropEditing;

/// <summary>The natural props of a world: what stands on a tile, and the parts that change them.</summary>
public sealed class WorldProps
{
    private readonly Lock _gate;
    private readonly ChunkStreamer _streamer;

    internal WorldProps(
        Lock gate,
        ChunkStreamer streamer,
        PropStrikes strikes,
        PropStateReceiver received,
        TreeTending trees,
        PropRegrowth regrowth)
    {
        _gate = gate;
        _streamer = streamer;
        this.Strikes = strikes;
        this.Received = received;
        this.Trees = trees;
        this.Regrowth = regrowth;
    }

    /// <summary>Gets the striking of props.</summary>
    public PropStrikes Strikes { get; }

    /// <summary>Gets the taking over of prop states the server tells of.</summary>
    public PropStateReceiver Received { get; }

    /// <summary>Gets the planting and staging of trees.</summary>
    public TreeTending Trees { get; }

    /// <summary>Gets the coming back of felled and mined props.</summary>
    public PropRegrowth Regrowth { get; }

    /// <summary>
    /// Reads the natural prop anchored on <paramref name="worldTileX"/>, <paramref name="worldTileY"/>, if present
    /// (including destroyed props so remnant stumps/rubble and metadata remain inspectable).
    /// </summary>
    /// <param name="worldTileX">World tile X.</param>
    /// <param name="worldTileY">World tile Y.</param>
    /// <param name="prop">Resolved prop snapshot.</param>
    /// <returns><see langword="true"/> when a prop exists at the coordinate; otherwise <see langword="false"/>.</returns>
    public bool TryGetPropAt(int worldTileX, int worldTileY, out MapProp prop)
    {
        ChunkTile at = ChunkTile.Of(worldTileX, worldTileY);

        lock (_gate)
        {
            int index = _streamer.FindPropLocked(in at, out Chunk2D chunk);
            if (index < 0)
            {
                prop = default;
                return false;
            }

            prop = chunk.Props[index];
            return true;
        }
    }

    /// <summary>
    /// Peeks at the active (non-destroyed) natural prop anchored on <paramref name="worldTileX"/>,
    /// <paramref name="worldTileY"/> if the owning chunk is resident, without generating chunks or allocating.
    /// </summary>
    /// <param name="worldTileX">World tile X.</param>
    /// <param name="worldTileY">World tile Y.</param>
    /// <param name="prop">Resolved active prop snapshot when found.</param>
    /// <returns><see langword="true"/> when a resident, non-destroyed prop exists at the coordinate; otherwise <see langword="false"/>.</returns>
    public bool TryPeekPropAt(int worldTileX, int worldTileY, out MapProp prop)
    {
        if (!this.HasActivePropAt(worldTileX, worldTileY))
        {
            prop = default;
            return false;
        }

        (int cx, int cy, int lx, int ly) = ChunkTile.Of(worldTileX, worldTileY);

        lock (_gate)
        {
            if (!_streamer.TryGet(cx, cy, out Chunk2D? chunk) || chunk is null)
            {
                prop = default;
                return false;
            }

            int idx = chunk.Props.FindIndexAt(lx, ly);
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

    /// <summary>
    /// Gets whether a tree that is not full grown stands on the tile (a stump or a sapling). It does not block movement, but
    /// nothing is built on it: dig the stump up first (ADR-040 D1).
    /// </summary>
    /// <param name="worldTileX">World tile X.</param>
    /// <param name="worldTileY">World tile Y.</param>
    /// <returns><see langword="true"/> for a standing stump or sapling.</returns>
    public bool HasGrowingTreeAt(int worldTileX, int worldTileY) =>
        this.TryGetPropAt(worldTileX, worldTileY, out MapProp prop) &&
        !prop.Destructibility.IsDestroyed &&
        prop.GrowthStage is TreeGrowthStage.Stump or TreeGrowthStage.Sapling;

    /// <summary>
    /// Evaluates whether an active natural prop with physical collision occupies the specified world tile.
    /// Chopped trees or mined ores with destroyed status are automatically treated as non-solid.
    /// </summary>
    public bool HasSolidPropAt(int worldTileX, int worldTileY)
    {
        ChunkTile at = ChunkTile.Of(worldTileX, worldTileY);
        if (!_streamer.TryGet(at.ChunkX, at.ChunkY, out Chunk2D? chunk) || chunk is null)
        {
            return false;
        }

        return chunk.Props.HasSolidAt(at.LocalX, at.LocalY);
    }

    /// <summary>
    /// Evaluates whether any active (non-destroyed) natural prop—solid or non-solid—occupies the specified world tile
    /// without generating missing chunks.
    /// </summary>
    public bool HasActivePropAt(int worldTileX, int worldTileY)
    {
        ChunkTile at = ChunkTile.Of(worldTileX, worldTileY);
        if (!_streamer.TryGet(at.ChunkX, at.ChunkY, out Chunk2D? chunk) || chunk is null)
        {
            return false;
        }

        return chunk.Props.HasActiveAt(at.LocalX, at.LocalY);
    }
}
