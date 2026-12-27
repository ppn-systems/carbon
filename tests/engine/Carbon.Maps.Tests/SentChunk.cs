// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Chunks.S2C;
using Carbon.Maps.Networking;
using Carbon.Maps.Streaming;
using Nalix.Codec.Pooling;

namespace Carbon.Maps.Tests;

/// <summary>A chunk as the server sends it: a leased packet the mapper fills, as the handler does.</summary>
internal static class SentChunk
{
    public static MapChunkDelta Of(ChunkDelta delta)
    {
        MapChunkDelta packet = PacketFactory<MapChunkDelta>.Acquire();
        ChunkDeltaPacketMapper.PopulatePacket(delta, packet);
        return packet;
    }
}
