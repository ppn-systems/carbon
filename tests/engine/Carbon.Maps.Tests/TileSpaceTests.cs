// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Maps.Data;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>A position and its tile, the middle of a tile and the chunk of a position, on both sides of the origin.</summary>
public sealed class TileSpaceTests
{
    private const float Tile = 32f;

    [Theory]
    [InlineData(0f, 0)]
    [InlineData(31.999f, 0)]
    [InlineData(32f, 1)]
    [InlineData(-0.001f, -1)]
    [InlineData(-32f, -1)]
    [InlineData(-32.001f, -2)]
    public void TileOf_OnAndBesideABorder_TakesTheTileThatBeginsThere(float coordinate, int expected) =>
        TileSpace.TileOf(coordinate, Tile).Should().Be(expected);

    [Fact]
    public void TileOf_Position_FloorsEachAxisOnItsOwn() =>
        TileSpace.TileOf(new Vector2(-0.5f, 64f), Tile).Should().Be((-1, 2));

    [Theory]
    [InlineData(0, 16f)]
    [InlineData(2, 80f)]
    [InlineData(-1, -16f)]
    public void Middle_OfATile_LiesHalfATileFromItsBorder(int tile, float expected) =>
        TileSpace.Middle(tile, Tile).Should().Be(expected);

    [Fact]
    public void Middle_OfATile_LiesOnThatTile() =>
        TileSpace.TileOf(TileSpace.Middle(-3, 4, Tile), Tile).Should().Be((-3, 4));

    [Theory]
    [InlineData(1023.999f, 0)]
    [InlineData(1024f, 1)]
    [InlineData(-0.001f, -1)]
    [InlineData(-1024f, -1)]
    [InlineData(-1024.001f, -2)]
    public void ChunkOf_OnAndBesideABorder_TakesTheChunkThatBeginsThere(float coordinate, int expected) =>
        TileSpace.ChunkOf(new Vector2(coordinate, coordinate), Tile).Should().Be((expected, expected));
}
