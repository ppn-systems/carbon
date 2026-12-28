// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Caverns;
using Carbon.Maps.Landmarks.Balloons;
using Carbon.Maps.Landmarks.Outposts;
using Carbon.Maps.Streaming;

namespace Carbon.Maps.Landmarks;

/// <summary>
/// Puts what the generator places by cells of its own, cave mouths, moored balloons and outposts, into a world as its chunks load.
/// Server and client use the same one, so both build the same.
/// </summary>
public sealed class GeneratedSiteStreamer
{
    private readonly CavePortalStreamer _caves;
    private readonly WildBalloonStreamer _balloons;
    private readonly OutpostStreamer _outposts;

    /// <summary>Initializes a new instance of the <see cref="GeneratedSiteStreamer"/> class.</summary>
    /// <param name="world">The world to build in.</param>
    /// <param name="onCryptChestPlaced">Told of each cavern crypt chest placed.</param>
    /// <param name="onMinerCache">Told of each miner's cache that stands.</param>
    public GeneratedSiteStreamer(
        ChunkWorld2D world, Action<int, int>? onCryptChestPlaced = null, Action<int, int, bool>? onMinerCache = null)
    {
        _caves = new CavePortalStreamer(world, onCryptChestPlaced, onMinerCache);
        _balloons = new WildBalloonStreamer(world);
        _outposts = new OutpostStreamer(world);
    }

    /// <summary>Places what belongs to the chunk.</summary>
    /// <returns>How many structures were placed.</returns>
    public int EnsureForChunk(int chunkX, int chunkY, ISet<long>? touchedChunks = null) =>
        _caves.EnsureCellForChunk(chunkX, chunkY, touchedChunks) +
        _balloons.Ensure(chunkX, chunkY, chunkX, chunkY, touchedChunks) +
        _outposts.Ensure(chunkX, chunkY, chunkX, chunkY, touchedChunks);

    /// <summary>Places what belongs to the chunks within <paramref name="chunkRadius"/> of the centre.</summary>
    /// <returns>How many structures were placed.</returns>
    public int EnsureAround(int centerChunkX, int centerChunkY, int chunkRadius, ISet<long>? touchedChunks = null) =>
        _caves.EnsureAroundChunkRadius(centerChunkX, centerChunkY, chunkRadius, touchedChunks) +
        _balloons.Ensure(
            centerChunkX - chunkRadius, centerChunkY - chunkRadius, centerChunkX + chunkRadius, centerChunkY + chunkRadius, touchedChunks) +
        _outposts.Ensure(
            centerChunkX - chunkRadius, centerChunkY - chunkRadius, centerChunkX + chunkRadius, centerChunkY + chunkRadius, touchedChunks);
}
