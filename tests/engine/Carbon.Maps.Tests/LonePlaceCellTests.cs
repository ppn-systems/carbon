// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Threading;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks.Balloons;
using Carbon.Maps.Landmarks.Outposts;
using Carbon.Maps.Landmarks.Places;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Hashing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>
/// Where the balloons, outposts and lone places of a seed stand, and how many of their cells a chunk and a prewarm pass
/// resolve, recorded before the search of their cells was written once (prompt 413).
/// </summary>
[Collection(GenerationAllocationGroup.Name)]
public sealed class LonePlaceCellTests
{
    // Cells counted on each side of the origin: more than anything near it asks for.
    private const int Counted = 8;

    [Theory]
    [InlineData(1UL, 1422147550905217190UL)]
    [InlineData(777UL, 10354959429575192172UL)]
    [InlineData(1337UL, 7976293003815968363UL)]
    public void GetCell_OfEveryKind_AroundTheOrigin_HoldsTheRecordedSites(ulong seed, ulong fingerprint)
    {
        ProceduralWorldGenerator generator = SharedGenerators.ForSeed(seed);
        CultureInfo culture = CultureInfo.InvariantCulture;
        StringBuilder text = new();
        for (int y = -2; y <= 1; y++)
        {
            for (int x = -2; x <= 1; x++)
            {
                WildBalloonSite balloon = generator.Balloons.GetCell(x, y);
                OutpostSite outpost = generator.Outposts.GetCell(x, y);
                _ = text.Append(culture, $"{x},{y} balloon {balloon.Exists} {balloon.TileX} {balloon.TileY}\n");
                _ = text.Append(
                    culture,
                    $"outpost {outpost.Exists} {outpost.TileX} {outpost.TileY} {outpost.Kind} {outpost.Variant} {outpost.Orientation}\n");
                foreach (PlaceSites kind in generator.Places)
                {
                    PlaceSite place = kind.GetCell(x, y);
                    _ = text.Append(culture, $"{kind.Kind} {place.Exists} {place.TileX} {place.TileY} {place.Variant}\n");
                }
            }
        }

        Fnv1a64.Hash(Encoding.UTF8.GetBytes(text.ToString())).Should().Be(fingerprint);
    }

    [Theory]
    [InlineData(0, 0, "4 7 3 4 1 7 4")]
    [InlineData(-36, -19, "1 2 1 1 1 1 1")]
    public void Streaming_TheChunksAroundATile_ResolvesTheRecordedNumberOfCells(int chunkX, int chunkY, string cells)
    {
        ProceduralWorldGenerator generator = new(1337UL) { PrewarmsSites = false };
        ChunkWorld2D world = new(generator, 32f);
        float chunk = Chunk2D.Size * 32f;

        // No stream: a named one has the chunks one beyond made ahead on the workers (ADR-214), whose cells would be
        // counted or not by how far those had got.
        world.UpdateAroundPosition(new Vector2(chunkX * chunk, chunkY * chunk), chunkRadius: 2, evictionRadius: 4);

        world.Chunks.Ahead!.Count.Should().Be(0, "nothing resolves cells behind the count");
        Resolved(generator).Should().Be(cells);
    }

    [Theory]
    [InlineData(0, 0, "5 7 6 4 4 7 4")]
    [InlineData(-36, -19, "2 5 2 2 2 2 1")]
    public void Request_OfOnePrewarmPass_ResolvesTheRecordedNumberOfCells(int chunkX, int chunkY, string cells)
    {
        ProceduralWorldGenerator generator = new(1337UL);

        generator.Sites.Request(chunkX, chunkY, chunkRadius: 2, stream: 1UL);
        SpinWait.SpinUntil(() => generator.Sites.IsIdle, TimeSpan.FromSeconds(120)).Should().BeTrue("the background work settles");

        Resolved(generator).Should().Be(cells);
    }

    // The cells each kind holds, in the order balloon, outpost, then the lone places.
    private static string Resolved(ProceduralWorldGenerator generator)
    {
        List<Func<int, int, bool>> kinds = [generator.Balloons.HasCell, generator.Outposts.HasCell];
        foreach (PlaceSites kind in generator.Places)
        {
            kinds.Add(kind.HasCell);
        }

        List<int> counts = [];
        foreach (Func<int, int, bool> has in kinds)
        {
            int count = 0;
            for (int y = -Counted; y < Counted; y++)
            {
                for (int x = -Counted; x < Counted; x++)
                {
                    count += has(x, y) ? 1 : 0;
                }
            }

            counts.Add(count);
        }

        return string.Join(' ', counts);
    }
}
