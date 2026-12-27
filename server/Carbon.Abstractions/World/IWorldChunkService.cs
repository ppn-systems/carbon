// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Chunks.S2C;
using Carbon.Maps.Networking;

namespace Carbon.Abstractions.World;

/// <summary>What a player reads of the land that changed.</summary>
public interface IWorldChunkService
{
    /// <summary>
    /// Populates a caller-owned (typically pooled) <see cref="FetchMapChunkReply"/> packet directly for the requested chunk
    /// when its revision exceeds <paramref name="knownRevision"/>, avoiding intermediate DTO allocation and field copying.
    /// Refuses a chunk outside the requester's reach.
    /// </summary>
    /// <param name="connectionId">The requesting connection.</param>
    /// <param name="chunkX">Chunk X.</param>
    /// <param name="chunkY">Chunk Y.</param>
    /// <param name="knownRevision">The client's cached revision of the chunk.</param>
    /// <param name="target">Destination pooled packet to populate.</param>
    /// <param name="isEndOfStream">Whether this packet concludes the stream batch.</param>
    /// <param name="columns">Optional caller-rented staging columns for zero-allocation population.</param>
    /// <returns>Whether a newer delta was populated into <paramref name="target"/>.</returns>
    bool TryPopulateChunkDeltaPacket(ulong connectionId, int chunkX, int chunkY, uint knownRevision, FetchMapChunkReply target, bool isEndOfStream = true, ChunkDeltaColumns? columns = null);
}
