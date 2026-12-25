// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Maps.S2C;
using Carbon.Maps.Networking;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>A chunk is sent in the tick and stored by the save, so both allocate only what they must.</summary>
public sealed class ChunkDeltaAllocationTests
{
    private const int WarmUp = 2_000;
    private const int Rounds = 1_000;
    private const int ArrayOverhead = 32;

    [Fact]
    public void PopulatePacket_AWarmChunk_AllocatesNothing()
    {
        ChunkDelta delta = EverySection();
        ChunkDeltaColumns columns = new();
        using MapChunkDelta target = new();

        long allocated = Allocated(() => ChunkDeltaPacketMapper.PopulatePacket(delta, target, columns));

        allocated.Should().Be(0L);
    }

    [Fact]
    public void Serialize_AWarmChunk_AllocatesItsResultAndNothingElse()
    {
        ChunkDelta delta = EverySection();
        int length = delta.Serialize(100UL).Length;

        long allocated = Allocated(() => _ = delta.Serialize(100UL));

        allocated.Should().BeLessThanOrEqualTo(Rounds * (long)(length + ArrayOverhead));
    }

    private static ChunkDelta EverySection() =>
        ChunkDelta.Deserialize(Convert.FromHexString(StoredFormatTests.ChunkWithEverySection), 100UL, TestStructures.Shipped);

    private static long Allocated(Action action)
    {
        for (int i = 0; i < WarmUp; i++)
        {
            action();
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < Rounds; i++)
        {
            action();
        }

        return GC.GetAllocatedBytesForCurrentThread() - before;
    }
}
