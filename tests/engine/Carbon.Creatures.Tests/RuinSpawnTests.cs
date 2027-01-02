// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Creatures.Spawning;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks.Places;
using Carbon.Maps.Settlements;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Creatures.Tests;

/// <summary>No monster of the underworld is born inside the walls of a ruin or on its chest (ADR-227 D12).</summary>
public sealed class RuinSpawnTests
{
    private const float TileSize = 32f;

    [Theory]
    [InlineData(PlaceKind.LeftHome)]
    [InlineData(PlaceKind.MinersCamp)]
    [InlineData(PlaceKind.RootTemple)]
    [InlineData(PlaceKind.GreatTemple)]
    public void TrySampleSpawnBiome_WithinTheWallsOfARuin_IsRefused(PlaceKind kind)
    {
        UnderworldWorldGenerator generator = new(new ProceduralWorldGenerator(1337UL));
        ChunkWorldSpawnSurface surface = new(new ChunkWorld2D(generator, tileSize: TileSize));
        PlaceSites sites = generator.Places.Single(p => p.Kind == kind);

        List<VillagePlacement> pieces = [];
        int ruins = 0;
        List<(int X, int Y)> born = [];
        for (int cy = -3; cy <= 3 && ruins < 4; cy++)
        {
            for (int cx = -3; cx <= 3 && ruins < 4; cx++)
            {
                PlaceSite site = sites.GetCell(cx, cy);
                if (!site.Exists)
                {
                    continue;
                }

                ruins++;
                pieces.Clear();
                sites.Expand(in site, pieces);
                int halfX = pieces.Max(p => System.Math.Abs(p.X - site.TileX));
                int halfY = pieces.Max(p => System.Math.Abs(p.Y - site.TileY));
                IEnumerable<(int X, int Y)> within =
                    from y in Enumerable.Range(site.TileY - halfY, (2 * halfY) + 1)
                    from x in Enumerable.Range(site.TileX - halfX, (2 * halfX) + 1)
                    select (x, y);
                born.AddRange(within.Concat(pieces.Where(p => p.Type == StructureKind.OldChest || p.Type == StructureKind.MinerCache).Select(p => (p.X, p.Y)))
                    .Where(t => surface.TrySampleSpawnBiome(new Vector2(t.X + 0.5f, t.Y + 0.5f) * TileSize, out _)));
            }
        }

        ruins.Should().BeGreaterThan(0, "the seed lays ruins of every kind");
        born.Should().BeEmpty("the walls of a {0} and what they hold are no place to be born", kind);
    }
}
