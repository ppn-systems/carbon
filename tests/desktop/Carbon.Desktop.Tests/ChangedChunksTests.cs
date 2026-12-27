// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Desktop.Networking.Session;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The chunks to draw again, on their own: which a tile touches, and each listed once until drained.</summary>
public sealed class ChangedChunksTests
{
    private readonly ChangedChunks _changed = new(new System.Threading.Lock());

    [Theory]
    [InlineData(16, 16, 1)]
    [InlineData(32, 16, 2)]
    [InlineData(31, 31, 4)]
    public void QueueMapAround_TakesEveryChunkATileOrItsNeighboursAreIn(int tileX, int tileY, int chunks)
    {
        _changed.QueueMapAround(tileX, tileY);
        _changed.QueueMapAround(tileX, tileY);

        _changed.Maps.Should().HaveCount(chunks).And.OnlyHaveUniqueItems();
    }

    [Fact]
    public void QueueMeshesAround_ReachesAsFarAsItIsTold()
    {
        _changed.QueueMeshesAround(16, 16, 32);

        _changed.Meshes.Should().HaveCount(9);
    }

    [Fact]
    public void DrainChangedChunks_HandsEachListOnceAndLeavesTheWholeChunks()
    {
        _changed.AddWhole(4, 4);
        _changed.AddMap(1, 0);
        _changed.QueueTile(16, 16);
        List<(int ChunkX, int ChunkY)> maps = [];
        List<(int ChunkX, int ChunkY)> meshes = [];
        List<(int ChunkX, int ChunkY)> tiles = [];

        _changed.DrainChangedChunks(maps, meshes, tiles);

        maps.Should().Equal((1, 0));
        meshes.Should().BeEmpty();
        tiles.Should().Equal((0, 0));
        _changed.Maps.Should().BeEmpty();
        _changed.Whole.Should().Equal((4, 4));
    }

    [Fact]
    public void Clear_ForgetsEverything()
    {
        _changed.AddWhole(4, 4);
        _changed.QueueMeshesAround(16, 16, 1);

        _changed.Clear();

        _changed.Whole.Should().BeEmpty();
        _changed.Meshes.Should().BeEmpty();
    }
}
