// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Generators;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Landmarks.Places;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Maps.Tests;

/// <summary>Where wrecks and sunken temples lie, and what is laid there (ADR-211 D1, D2).</summary>
public sealed class SeaSiteTests(ITestOutputHelper output)
{
    // Tiles to each side of the origin: a square of 9600 tiles a side, 64 cells of wrecks and 36 of temples.
    private const int Half = 4800;

    public static TheoryData<ulong> Seeds => new() { 1UL, 2UL, 777UL, 1337UL };

    [Theory]
    [MemberData(nameof(Seeds))]
    public void Places_LieInDeepSeaOnEveryTile_FarFromTheAbyssTheSpawnAndEachOther(ulong seed)
    {
        ProceduralWorldGenerator generator = SharedGenerators.ForSeed(seed);
        List<(SeaSites Kind, PlaceSite Site)> found = [.. Sea(generator, Half)];
        foreach ((SeaSites kind, PlaceSite site) in found)
        {
            string name = $"seed {seed} {kind.Kind} at ({site.TileX}, {site.TileY})";
            for (int dy = -SeaSites.DeepRadius; dy <= SeaSites.DeepRadius; dy++)
            {
                for (int dx = -SeaSites.DeepRadius; dx <= SeaSites.DeepRadius; dx++)
                {
                    WaterDepth.TierOf(generator.SampleTile(site.TileX + dx, site.TileY + dy)).Should()
                        .Be(WaterDepthTier.Deep, "{0}: the tile at {1},{2} from it", name, dx, dy);
                }
            }

            for (int dy = -SeaSites.LairClearance; dy <= SeaSites.LairClearance; dy += 8)
            {
                for (int dx = -SeaSites.LairClearance; dx <= SeaSites.LairClearance; dx += 8)
                {
                    WaterDepth.TierOf(generator.SampleTile(site.TileX + dx, site.TileY + dy)).Should()
                        .NotBe(WaterDepthTier.Abyss, "{0}: no lair is near", name);
                }
            }

            Distance(site, 0, 0).Should().BeGreaterThanOrEqualTo(SeaSites.SpawnClearance, name);
            foreach ((SeaSites _, PlaceSite other) in found.Where(other => other.Site != site))
            {
                Distance(site, other.TileX, other.TileY).Should().BeGreaterThanOrEqualTo(SeaSites.SiteClearance, name);
            }
        }

        int wrecks = found.Count(place => place.Kind.Kind == PlaceKind.Shipwreck);
        int temples = found.Count - wrecks;
        output.WriteLine($"seed {seed}: {wrecks} wrecks and {temples} temples in {2 * Half} x {2 * Half} tiles");
        wrecks.Should().BeGreaterThanOrEqualTo(8, "a sea is found in many cells");
        temples.Should().BeGreaterThanOrEqualTo(4);
    }

    [Fact]
    public void Places_AreTheSameWhateverOrderTheyAreAskedIn()
    {
        ProceduralWorldGenerator other = new(2UL);
        List<PlaceSite> backwards = [.. Sea(other, 2400, backwards: true).Select(place => place.Site)];

        backwards.Should().NotBeEmpty()
            .And.BeEquivalentTo(Sea(SharedGenerators.ForSeed(2UL), 2400).Select(place => place.Site));
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void Streaming_LaysTheAnchorAndTheChest_AndBoatsPassOverBoth(ulong seed)
    {
        ProceduralWorldGenerator generator = SharedGenerators.ForSeed(seed);
        foreach ((SeaSites kind, PlaceSite site) in Sea(generator, Half).GroupBy(place => place.Kind.Kind).Select(group => group.First()))
        {
            string name = $"seed {seed} {kind.Kind} at ({site.TileX}, {site.TileY})";
            ChunkWorld2D world = new(generator);
            world.UpdateAroundPosition(Centre(site.TileX, site.TileY), chunkRadius: 1, evictionRadius: 3);
            _ = new GeneratedSiteStreamer(world)
                .EnsureAround(Chunk2D.ToChunkCoord(site.TileX), Chunk2D.ToChunkCoord(site.TileY), 1);

            world.Buildings.TryGetStructure(site.TileX, site.TileY, out StructureTile anchor).Should().BeTrue(name);
            anchor.Type.Should().Be(kind.AnchorKind, name);
            (int x, int y) = kind.ChestTile(in site);
            world.Buildings.TryGetStructure(x, y, out StructureTile chest).Should().BeTrue(name);
            chest.Type.Should().Be(StructureKind.SeaChest, name);
            world.Physics.FloatsHull(Centre(site.TileX, site.TileY)).Should().BeTrue("{0}: nothing stops a boat", name);
            world.Physics.FloatsHull(Centre(x, y)).Should().BeTrue("{0}: nothing stops a boat", name);
        }
    }

    private static IEnumerable<(SeaSites Kind, PlaceSite Site)> Sea(ProceduralWorldGenerator generator, int half, bool backwards = false)
    {
        IEnumerable<SeaSites> kinds = generator.Places.OfType<SeaSites>();
        foreach (SeaSites kind in backwards ? kinds.Reverse() : kinds)
        {
            int cells = half / kind.Grid.CellTiles;
            for (int i = 0; i < 4 * cells * cells; i++)
            {
                int at = backwards ? (4 * cells * cells) - 1 - i : i;
                PlaceSite site = kind.GetCell((at % (2 * cells)) - cells, (at / (2 * cells)) - cells);
                if (site.Exists)
                {
                    yield return (kind, site);
                }
            }
        }
    }

    private static Vector2 Centre(int x, int y) => new((x + 0.5f) * 32f, (y + 0.5f) * 32f);

    private static double Distance(PlaceSite site, int x, int y) =>
        Math.Sqrt(Math.Pow(site.TileX - (double)x, 2) + Math.Pow(site.TileY - (double)y, 2));
}
