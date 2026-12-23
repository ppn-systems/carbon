// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

public sealed class ChunkIndexTests
{
    [Fact]
    public void ChunkKeyComparer_ChunksAroundTheOrigin_HaveDistinctHashCodes()
    {
        HashSet<int> codes = [];
        for (int x = -100; x < 100; x++)
        {
            for (int y = -100; y < 100; y++)
            {
                codes.Add(ChunkKeyComparer.Instance.GetHashCode(Chunk2D.PackKey(x, y)));
            }
        }

        codes.Count.Should().BeGreaterThan(39_900);
    }

    [Fact]
    public void SolidCircles_AfterPropEdits_MatchSolidProps()
    {
        ProceduralWorldGenerator generator = new(1337UL);
        Chunk2D chunk = new(0, 0);
        for (int cx = 0; chunk.SolidProps.Count < 3 && cx < 64; cx++)
        {
            chunk.Reset(cx, 0);
            generator.PopulateChunk(chunk, cx, 0, generator.Settings.Frequency, generator.Settings.TileSize);
        }

        chunk.SolidProps.Count.Should().BeGreaterThanOrEqualTo(3);
        AssertInStep(chunk);

        int index = chunk.FindPropIndexAt(chunk.SolidProps[0].LocalTileX, chunk.SolidProps[0].LocalTileY);
        chunk.SetProp(index, chunk.Props[index] with { IsSolid = false });
        AssertInStep(chunk);

        chunk.RemoveProps(p => p.LocalTileX == chunk.SolidProps[0].LocalTileX).Should().BeGreaterThan(0);
        AssertInStep(chunk);

        chunk.ClearProps();
        chunk.SolidCircles.Length.Should().Be(0);
    }

    private static void AssertInStep(Chunk2D chunk)
    {
        chunk.SolidCircles.Length.Should().Be(chunk.SolidProps.Count);
        for (int i = 0; i < chunk.SolidProps.Count; i++)
        {
            chunk.SolidCircles[i].Center.Should().Be(chunk.SolidProps[i].CollisionCenter);
            chunk.SolidCircles[i].Radius.Should().Be(chunk.SolidProps[i].CollisionRadius);
        }
    }
}
