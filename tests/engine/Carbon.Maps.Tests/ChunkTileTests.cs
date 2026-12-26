// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Data;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

public sealed class ChunkTileTests
{
    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(1, 0, 1)]
    [InlineData(31, 0, 31)]
    [InlineData(32, 1, 0)]
    [InlineData(33, 1, 1)]
    [InlineData(-1, -1, 31)]
    [InlineData(-31, -1, 1)]
    [InlineData(-32, -1, 0)]
    [InlineData(-33, -2, 31)]
    [InlineData(-64, -2, 0)]
    [InlineData(-65, -3, 31)]
    [InlineData(-1_000_000, -31250, 0)]
    [InlineData(-1_000_001, -31251, 31)]
    [InlineData(int.MaxValue, 67_108_863, 31)]
    [InlineData(int.MinValue, -67_108_864, 0)]
    [InlineData(int.MinValue + 1, -67_108_864, 1)]
    public void Of_WorldTile_GivesChunkAndLocalTile(int tile, int chunk, int local)
    {
        ChunkTile.Of(tile, 0).Should().Be(new ChunkTile(chunk, 0, local, 0));
        ChunkTile.Of(0, tile).Should().Be(new ChunkTile(0, chunk, 0, local));
    }
}
