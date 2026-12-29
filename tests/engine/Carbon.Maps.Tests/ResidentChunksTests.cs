// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>A loaded chunk is found by its own coordinates only, also when another 64 chunks away was loaded after it.</summary>
public sealed class ResidentChunksTests
{
    private readonly ResidentChunks _chunks = new();

    [Theory]
    [InlineData(3, 5, 67, 5)]
    [InlineData(-1, -1, 63, -65)]
    public void TryGet_TwoChunksWhoseCoordinatesWrapToTheSamePlace_FindsEach(int x, int y, int farX, int farY)
    {
        Chunk2D near = new(x, y);
        Chunk2D far = new(farX, farY);

        _chunks.Put(near);
        _chunks.TryGet(farX, farY, out _).Should().BeFalse("only the first is loaded");
        _chunks.Put(far);

        this.Get(x, y).Should().BeSameAs(near);
        this.Get(farX, farY).Should().BeSameAs(far);
        _chunks.Count.Should().Be(2);
    }

    [Fact]
    public void Remove_AChunk_LeavesTheOtherAtItsPlace()
    {
        Chunk2D near = new(0, 0);
        Chunk2D far = new(64, 64);
        _chunks.Put(near);
        _chunks.Put(far);

        _chunks.Remove(near).Should().BeTrue();
        this.Get(0, 0).Should().BeNull();
        this.Get(64, 64).Should().BeSameAs(far);

        _chunks.Remove(far).Should().BeTrue();
        this.Get(64, 64).Should().BeNull();
        _chunks.Remove(far).Should().BeFalse("it is gone already");
    }

    [Fact]
    public void Put_AtCoordinatesThatAreLoaded_ReplacesTheChunk()
    {
        Chunk2D rebuilt = new(7, -9);
        _chunks.Put(new Chunk2D(7, -9));

        _chunks.Put(rebuilt);

        this.Get(7, -9).Should().BeSameAs(rebuilt);
        _chunks.Count.Should().Be(1);
    }

    private Chunk2D? Get(int x, int y) => _chunks.TryGet(x, y, out Chunk2D? chunk) ? chunk : null;
}
