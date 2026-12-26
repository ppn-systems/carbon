// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Props;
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
        for (int cx = 0; Solid(chunk).Length < 3 && cx < 64; cx++)
        {
            chunk.Reset(cx, 0);
            generator.PopulateChunk(chunk, cx, 0, generator.Settings.Frequency, generator.Settings.TileSize);
        }

        Solid(chunk).Length.Should().BeGreaterThanOrEqualTo(3);
        AssertInStep(chunk);

        MapProp first = Solid(chunk)[0];
        int index = chunk.Props.FindIndexAt(first.LocalTileX, first.LocalTileY);
        chunk.Props.Set(index, chunk.Props[index] with { IsSolid = false });
        AssertInStep(chunk);

        int column = Solid(chunk)[0].LocalTileX;
        chunk.Props.RemoveAll(p => p.LocalTileX == column).Should().BeGreaterThan(0);
        AssertInStep(chunk);

        _ = chunk.Props.RemoveAll(static _ => true);
        chunk.Props.SolidCircles.Length.Should().Be(0);
    }

    private static MapProp[] Solid(Chunk2D chunk) => [.. chunk.Props.Where(static p => p.HasCollision)];

    private static void AssertInStep(Chunk2D chunk)
    {
        MapProp[] solid = Solid(chunk);
        chunk.Props.SolidCircles.Length.Should().Be(solid.Length);
        for (int i = 0; i < solid.Length; i++)
        {
            chunk.Props.SolidCircles[i].Center.Should().Be(solid[i].CollisionCenter);
            chunk.Props.SolidCircles[i].Radius.Should().Be(solid[i].CollisionRadius);
        }
    }
}
