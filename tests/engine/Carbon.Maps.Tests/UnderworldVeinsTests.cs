// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Maps.Caverns;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Topography;
using Carbon.Maps.Underworld;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>The veins of the underworld (ADR-227 D11): in thin groups off the ways, richer the further out.</summary>
public sealed class UnderworldVeinsTests
{
    private const ulong Seed = 1337UL;

    // Ordinary veins for a tile one can stand on: thin, as the underworld has no edge.
    private const double FewestPerTile = 0.0035;
    private const double MostPerTile = 0.009;

    // What one screen shows, the most ordinary veins it may hold and what it holds in the middle case at most.
    private const int ScreenWidth = 32;
    private const int ScreenHeight = 18;
    private const int MostOnAScreen = 10;
    private const int UsualOnAScreen = 5;

    private static readonly ulong[] s_seeds = [1337UL, 7UL, 90210UL];

    // A distance from the start inside each tier of the ground.
    private static readonly int[] s_bands = [300, 1000, 2000, 3300];

    private static readonly HashSet<MapPropKind> s_ordinary =
    [
        MapPropKind.CoalDeposit, MapPropKind.CopperVein, MapPropKind.IronVein, MapPropKind.SilverVein, MapPropKind.GoldVein,
        MapPropKind.EmberiteVein, MapPropKind.StarfallVein, MapPropKind.CrystalCluster,
    ];

    private static readonly HashSet<MapPropKind> s_veins =
    [
        MapPropKind.CoalDeposit, MapPropKind.CopperVein, MapPropKind.IronVein, MapPropKind.SilverVein, MapPropKind.GoldVein,
        MapPropKind.EmberiteVein, MapPropKind.StarfallVein, MapPropKind.CrystalCluster, MapPropKind.GlowcapBed,
        MapPropKind.PearlClam, MapPropKind.GeodeBoulder, MapPropKind.ResonantVein, MapPropKind.SlagheartVein,
    ];

    // What a mine near the start never holds, and rough gems.
    private static readonly MapPropKind[] s_ofFurtherOn =
        [MapPropKind.SilverVein, MapPropKind.GoldVein, MapPropKind.EmberiteVein, MapPropKind.StarfallVein, MapPropKind.GeodeBoulder];

    [Fact]
    public void Veins_NeverStandOnAWay()
    {
        UnderworldRig rig = new(Seed);
        List<(int X, int Y, MapProp Prop)> veins = Veins(tilesOut: 900);

        veins.Should().NotBeEmpty();
        veins.Should().NotContain(v => rig.Ground.SampleTile(v.X, v.Y).Soil != UnderworldSoil.Floor);
    }

    // Everything the chunks hold is asked, so a vein, a rock and a great rock alike.
    [Theory]
    [InlineData(1337UL)]
    [InlineData(4242UL)]
    [InlineData(7UL)]
    public void Props_VeinsAndRocksAlike_NeverStandInAPoolOfLava(ulong seed)
    {
        UnderworldWorldGenerator generator = new(seed);
        float tileSize = generator.Settings.TileSize;
        Chunk2D chunk = new(0, 0);
        int lava = 0;
        int stood = 0;
        List<MapProp> inLava = [];
        for (int cy = -14; cy <= 14; cy++)
        {
            for (int cx = -14; cx <= 14; cx++)
            {
                generator.PopulateChunk(chunk, cx, cy);
                for (int ly = 0; ly < Chunk2D.Size; ly++)
                {
                    for (int lx = 0; lx < Chunk2D.Size; lx++)
                    {
                        lava += chunk.GetTile(lx, ly).IsLava ? 1 : 0;
                    }
                }

                foreach (MapProp prop in chunk.Props)
                {
                    stood++;
                    int x = (int)Math.Floor(prop.WorldPosition.X / tileSize) - (cx * Chunk2D.Size);
                    int y = (int)Math.Floor(prop.WorldPosition.Y / tileSize) - (cy * Chunk2D.Size);
                    if (chunk.GetTile(x, y).IsLava)
                    {
                        inLava.Add(prop);
                    }
                }
            }
        }

        lava.Should().BeGreaterThan(1000);
        stood.Should().BeGreaterThan(1000);
        inLava.Should().BeEmpty();
    }

    [Fact]
    public void Veins_NearTheStart_HoldNoOreOfFurtherOnAndNoGem()
    {
        // Every tile of the first tier, which is where the nearest ascent can be.
        List<(int X, int Y, MapProp Prop)> near =
            [.. Veins(tilesOut: 400).Where(v => ZoneProgression.GetZoneTier(Seed, v.X, v.Y) == 0)];

        (int x, int y) = new UnderworldWorldGenerator(Seed).SpawnTile;
        ZoneProgression.GetZoneTier(Seed, x, y).Should().Be(0, "the nearest ascent lies in the first tier");
        near.Should().NotBeEmpty();
        near.Select(v => v.Prop.Type).Should().NotContain(kind => s_ofFurtherOn.Contains(kind));
    }

    [Fact]
    public void Veins_FarOut_HoldTheOresOfTheRichestMines()
    {
        MapPropKind[] far = [.. Veins(tilesOut: 3300, inner: 3200).Select(v => v.Prop.Type).Distinct()];

        far.Should().Contain([MapPropKind.EmberiteVein, MapPropKind.GoldVein, MapPropKind.StarfallVein, MapPropKind.GeodeBoulder]);
    }

    [Fact]
    public void Veins_OfEveryRegionAndBand_AreThinnerThanInAMineAndMostlyOrdinary()
    {
        double mine = OrdinaryVeinsPerTileOfAMine();
        foreach (ulong seed in s_seeds)
        {
            foreach (int band in s_bands)
            {
                foreach ((UnderworldRegion region, (int tiles, int ordinary, int own)) in Survey(seed, band))
                {
                    double perTile = (double)ordinary / tiles;

                    perTile.Should().BeInRange(FewestPerTile, MostPerTile, "{0} at {1}, seed {2}", region, band, seed);
                    perTile.Should().BeLessThan(mine);
                    own.Should().BePositive("{0} at {1}, seed {2} has its own material", region, band, seed);
                    ordinary.Should().BeGreaterThan(own);
                }
            }
        }
    }

    [Fact]
    public void Veins_NeverFillAScreen()
    {
        List<int> screens = [];
        foreach (ulong seed in s_seeds)
        {
            foreach (int band in s_bands)
            {
                screens.AddRange(Screens(seed, band));
            }
        }

        screens.Sort();

        screens[^1].Should().BeLessThanOrEqualTo(MostOnAScreen);
        screens[screens.Count / 2].Should().BeInRange(1, UsualOnAScreen);
    }

    // How many ordinary veins every screen about a walker holds, in a square of ground at a distance from the start.
    private static List<int> Screens(ulong seed, int band)
    {
        const int Chunks = 12;
        const int Side = Chunks * Chunk2D.Size;
        UnderworldWorldGenerator generator = new(seed);
        UnderworldRig rig = new(seed);
        float tileSize = generator.Settings.TileSize;
        int first = band / Chunk2D.Size;
        int origin = first * Chunk2D.Size;

        // Veins above and left of each corner, so that a screen is counted by its four corners.
        int[,] sum = new int[Side + 1, Side + 1];
        Chunk2D chunk = new(0, 0);
        for (int cy = 0; cy < Chunks; cy++)
        {
            for (int cx = 0; cx < Chunks; cx++)
            {
                generator.PopulateChunk(chunk, first + cx, cy);
                foreach (MapProp prop in chunk.Props)
                {
                    if (s_ordinary.Contains(prop.Type))
                    {
                        int x = (int)Math.Floor(prop.WorldPosition.X / tileSize) - origin;
                        int y = (int)Math.Floor(prop.WorldPosition.Y / tileSize);
                        sum[x + 1, y + 1]++;
                    }
                }
            }
        }

        for (int y = 1; y <= Side; y++)
        {
            for (int x = 1; x <= Side; x++)
            {
                sum[x, y] += sum[x - 1, y] + sum[x, y - 1] - sum[x - 1, y - 1];
            }
        }

        List<int> screens = [];
        for (int y = 0; y + ScreenHeight <= Side; y++)
        {
            for (int x = 0; x + ScreenWidth <= Side; x++)
            {
                if (rig.Ground.SampleTile(origin + x + (ScreenWidth / 2), y + (ScreenHeight / 2)).Soil is UnderworldSoil.Floor or UnderworldSoil.Way)
                {
                    screens.Add(
                        sum[x + ScreenWidth, y + ScreenHeight] - sum[x, y + ScreenHeight] - sum[x + ScreenWidth, y] + sum[x, y]);
                }
            }
        }

        return screens;
    }

    // Tiles to stand on, ordinary veins and the region's own, by region, of the chunks of a ring.
    private static Dictionary<UnderworldRegion, (int Tiles, int Ordinary, int Own)> Survey(ulong seed, int band)
    {
        const int Chunks = 360;
        UnderworldWorldGenerator generator = new(seed);
        UnderworldRig rig = new(seed);
        float tileSize = generator.Settings.TileSize;
        Dictionary<UnderworldRegion, (int Tiles, int Ordinary, int Own)> found = [];
        Chunk2D chunk = new(0, 0);
        for (int around = 0; around < Chunks; around++)
        {
            double angle = Math.Tau * around / Chunks;
            int cx = (int)Math.Round(band * Math.Cos(angle) / Chunk2D.Size);
            int cy = (int)Math.Round(band * Math.Sin(angle) / Chunk2D.Size);
            generator.PopulateChunk(chunk, cx, cy);
            for (int y = 0; y < Chunk2D.Size; y++)
            {
                for (int x = 0; x < Chunk2D.Size; x++)
                {
                    UnderworldTile tile = rig.Ground.SampleTile((cx * Chunk2D.Size) + x, (cy * Chunk2D.Size) + y);
                    if (tile.Soil is UnderworldSoil.Floor or UnderworldSoil.Way)
                    {
                        (int tiles, int ordinary, int own) = found.GetValueOrDefault(tile.Region);
                        found[tile.Region] = (tiles + 1, ordinary, own);
                    }
                }
            }

            foreach (MapProp prop in chunk.Props)
            {
                UnderworldRegion region = rig.Ground.SampleTile(
                    (int)Math.Floor(prop.WorldPosition.X / tileSize), (int)Math.Floor(prop.WorldPosition.Y / tileSize)).Region;
                (int tiles, int ordinary, int own) = found.GetValueOrDefault(region);
                found[region] = (
                    tiles,
                    ordinary + (s_ordinary.Contains(prop.Type) ? 1 : 0),
                    own + (prop.Type == UnderworldVeins.MaterialOf(region) ? 1 : 0));
            }
        }

        // A sliver of a region at the edge of the ring says nothing.
        return found.Where(f => f.Value.Tiles >= 4000).ToDictionary(f => f.Key, f => f.Value);
    }

    private static double OrdinaryVeinsPerTileOfAMine()
    {
        int veins = 0;
        int tiles = 0;
        foreach ((_, DeepShaftMine mine) in DeepShaftMine.Sample(2, s_seeds))
        {
            DeepShaftFloor floor = DeepShaftFloor.From(mine.Floor, mine.Site, mine.Reserved);
            for (int y = 0; y < CavernPocketPlan.GridSize; y++)
            {
                for (int x = 0; x < CavernPocketPlan.GridSize; x++)
                {
                    tiles += floor.IsOpen(x, y) ? 1 : 0;
                }
            }

            veins += mine.Props.Count(p => s_ordinary.Contains(p.Prop.Type));
        }

        return (double)veins / tiles;
    }

    // The veins of the chunks of rings around the origin: all of them near it, every eighth chunk far out.
    private static List<(int X, int Y, MapProp Prop)> Veins(int tilesOut, int inner = 0)
    {
        UnderworldWorldGenerator generator = new(Seed);
        float tileSize = generator.Settings.TileSize;
        int outer = tilesOut / Chunk2D.Size;
        int from = inner / Chunk2D.Size;
        int step = inner > 0 ? 8 : 1;
        Chunk2D chunk = new(0, 0);
        List<(int X, int Y, MapProp Prop)> veins = [];
        for (int cy = -outer; cy <= outer; cy += step)
        {
            for (int cx = -outer; cx <= outer; cx += step)
            {
                double length = Math.Sqrt(((double)cx * cx) + ((double)cy * cy));
                if (length > outer || length < from)
                {
                    continue;
                }

                generator.PopulateChunk(chunk, cx, cy);
                foreach (MapProp prop in chunk.Props)
                {
                    if (s_veins.Contains(prop.Type))
                    {
                        veins.Add(((int)Math.Floor(prop.WorldPosition.X / tileSize), (int)Math.Floor(prop.WorldPosition.Y / tileSize), prop));
                    }
                }
            }
        }

        return veins;
    }
}
