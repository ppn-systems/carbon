// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World;
using Carbon.Contracts.Maps.Chunks.S2C;
using Nalix.Codec.Pooling;

namespace Carbon.Host.Tests;

/// <summary>A chunk request as the packet handler makes it: the server fills a leased packet, or refuses.</summary>
internal static class ChunkAsk
{
    public static bool Try(AuthoritativeWorld world, ulong connectionId, int chunkX, int chunkY, out FetchMapChunkReply? packet)
    {
        FetchMapChunkReply leased = PacketFactory<FetchMapChunkReply>.Acquire();
        if (world.TryPopulateChunkDeltaPacket(connectionId, chunkX, chunkY, 0U, leased))
        {
            packet = leased;
            return true;
        }

        leased.Dispose();
        packet = null;
        return false;
    }
}
