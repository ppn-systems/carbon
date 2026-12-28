// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>The fall of an outpost is kept with its chunk (ADR-205 D7).</summary>
public sealed class OutpostDeltaTests
{
    [Fact]
    public void FallenBanner_SurvivesARoundTrip()
    {
        ChunkDelta delta = new(3, -4);
        delta.Buildings.SetFallen(5, 6);

        ChunkDelta loaded = ChunkDeltaCodec.Deserialize(
            ChunkDeltaCodec.Serialize(delta, currentTick: 0UL), currentTick: 0UL, TestStructures.Shipped);

        delta.IsEmpty.Should().BeFalse("a chunk with a fall has something to save");
        loaded.Buildings.HasFallen(5, 6).Should().BeTrue();
        loaded.Buildings.HasFallen(6, 5).Should().BeFalse();
    }
}
