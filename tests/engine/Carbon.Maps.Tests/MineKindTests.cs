// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Maps.Biomes;
using Carbon.Maps.Caverns;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Props;
using Carbon.Primitives.Random;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>The five kinds of mine, their traps and their caches (ADR-194 D3, D5, D6).</summary>
public sealed class MineKindTests
{
    private static readonly MineCatalog s_mines = MineCatalog.Shipped;

    // The lands an entrance can stand in: dry ground under the open sky.
    private static readonly BiomeKind[] s_entranceLands =
    [
        BiomeKind.LushPlains, BiomeKind.AncientForest, BiomeKind.BlossomWoods, BiomeKind.Savanna, BiomeKind.FrozenTundra,
        BiomeKind.AlpinePeaks, BiomeKind.DuneDesert, BiomeKind.RedMesa, BiomeKind.MistySwamp, BiomeKind.TropicalJungle,
        BiomeKind.VolcanicAshland,
    ];

    [Fact]
    public void EveryEntranceLand_LiesUnderExactlyOneKind()
    {
        foreach (BiomeKind land in s_entranceLands)
        {
            s_mines.Rows.Count(row => row.Biomes.Contains(land)).Should().Be(1, $"{land} can hold a mine");
        }
    }

    [Fact]
    public void EveryKind_HasItsRowComplete()
    {
        foreach (MineKind kind in Enum.GetValues<MineKind>())
        {
            MineRow row = s_mines[kind];
            row.Kind.Should().Be(kind);
            row.Bands.Should().NotBeEmpty($"{kind} has ores");
            row.Traps.Should().NotBeEmpty($"{kind} has a trap");
            row.Monsters.Count.Should().BeGreaterThanOrEqualTo(3, $"{kind} weighs three or four monsters up");
            foreach (MineOreTable ores in row.Bands)
            {
                ores.Shares.Sum().Should().BeApproximately(1f, 0.001f);
            }

            foreach (MineScatter trap in row.Traps)
            {
                s_mines.TryGetTrap(trap.Prop, out _).Should().BeTrue($"{trap.Prop} says what it does");
            }

            if (kind != MineKind.Stone)
            {
                row.Scatter.Select(item => item.Prop).Should().Contain(prop => prop >= MapPropKind.IcicleCluster, $"{kind} has decorations of its own");
            }
        }
    }

    [Fact]
    public void TrapDamageAndDensity_GrowWithTheTier()
    {
        s_mines.TrapDamageShare(0).Should().BeApproximately(0.08f, 0.001f);
        s_mines.TrapDamageShare(MineCatalog.LastTier).Should().BeApproximately(0.16f, 0.001f);
        s_mines.TrapDensity(0).Should().BeApproximately(1f, 0.001f);
        s_mines.TrapDensity(MineCatalog.LastTier).Should().BeApproximately(1.8f, 0.001f);
        for (int tier = 1; tier <= MineCatalog.LastTier; tier++)
        {
            s_mines.TrapDamageShare(tier).Should().BeGreaterThan(s_mines.TrapDamageShare(tier - 1));
            s_mines.TrapDensity(tier).Should().BeGreaterThan(s_mines.TrapDensity(tier - 1));
        }
    }

    [Theory]
    [InlineData(1337UL)]
    [InlineData(42UL)]
    [InlineData(7UL)]
    [InlineData(2024UL)]
    [InlineData(99UL)]
    [InlineData(555UL)]
    public void Traps_NeverLieByTheLadderNorCloseAWay_AndCachesKeepClearOfTheCrypt(ulong seed)
    {
        CavernWorldGenerator cavern = new(seed);
        int mines = 0;
        for (int cy = -5; cy <= 5 && mines < 14; cy++)
        {
            for (int cx = -5; cx <= 5 && mines < 14; cx++)
            {
                CaveEntranceSite site = cavern.Caves.GetCell(cx, cy);
                if (site.Exists)
                {
                    mines++;
                    AssertMine(cavern, in site);
                }
            }
        }

        mines.Should().BeGreaterThan(0);
    }

    [Fact]
    public void ShareOfAWallPiece_GoesToTheNextPieceOnOpenFloor()
    {
        CavernScatterPlacer placer = new(s_mines[MineKind.Stone]);
        CavernSpot open = new(20, 20, 20, 20, NearWall: false, CavernChamberKind.GrandHall);
        DeterministicRandom rng = new(1UL);
        CavernStance stance = CavernStance.Draw(in open, 32f, ref rng);
        List<CavernPropEntry> props = [];

        placer.TryPlace(in open, 0f, in stance, props).Should().BeTrue();

        props.Should().ContainSingle().Which.Prop.Type.Should().Be(MapPropKind.BonePile, "no cobweb hangs in the open, so bones lie there");
    }

    [Fact]
    public void SameSeed_LaysTheSameMine()
    {
        CavernWorldGenerator first = new(1337UL);
        CavernWorldGenerator second = new(1337UL);
        Chunk2D a = new(0, 0);
        Chunk2D b = new(0, 0);
        CaveEntranceSite site = first.Caves.GetCell(1, 1);
        for (int cy = 1; !site.Exists; cy++)
        {
            site = first.Caves.GetCell(1, cy);
        }

        first.PopulateChunk(a, site.TileX >> 5, site.TileY >> 5);
        second.PopulateChunk(b, site.TileX >> 5, site.TileY >> 5);

        b.Props.Should().Equal(a.Props, "the server and every client lay a mine out from the seed alone");
    }

    private static void AssertMine(CavernWorldGenerator cavern, in CaveEntranceSite site)
    {
        const int Half = CavernPocketPlan.HalfExtent;
        const int Size = CavernPocketPlan.GridSize;
        int left = site.TileX - Half;
        int top = site.TileY - Half;

        // What the pocket holds, read chunk by chunk.
        bool[] open = new bool[Size * Size];
        HashSet<(int X, int Y)> traps = [];
        Chunk2D chunk = new(0, 0);
        for (int cy = top >> 5; cy <= (top + Size - 1) >> 5; cy++)
        {
            for (int cx = left >> 5; cx <= (left + Size - 1) >> 5; cx++)
            {
                cavern.PopulateChunk(chunk, cx, cy);
                foreach (MapProp prop in chunk.Props)
                {
                    if (s_mines.TryGetTrap(prop.Type, out _))
                    {
                        _ = traps.Add(((cx * Chunk2D.Size) + prop.LocalTileX, (cy * Chunk2D.Size) + prop.LocalTileY));
                    }
                }
            }
        }

        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                MapTile tile = cavern.SampleTile(left + x, top + y);
                open[(y * Size) + x] = !tile.IsSolid;
            }
        }

        foreach ((int X, int Y) trap in traps)
        {
            long dx = trap.X - site.TileX;
            long dy = trap.Y - site.TileY;
            ((dx * dx) + (dy * dy)).Should().BeGreaterThan(8 * 8, $"the trap at {trap} lies clear of the ladder of ({site.TileX}, {site.TileY})");
        }

        bool[] reached = new bool[Size * Size];
        Queue<(int X, int Y)> next = new();
        next.Enqueue((Half, Half));
        reached[(Half * Size) + Half] = true;
        while (next.TryDequeue(out (int X, int Y) at))
        {
            foreach ((int dx, int dy) in (ReadOnlySpan<(int, int)>)[(1, 0), (-1, 0), (0, 1), (0, -1)])
            {
                int x = at.X + dx;
                int y = at.Y + dy;
                if (x >= 0 && x < Size && y >= 0 && y < Size && !reached[(y * Size) + x] && open[(y * Size) + x] &&
                    !traps.Contains((left + x, top + y)))
                {
                    reached[(y * Size) + x] = true;
                    next.Enqueue((x, y));
                }
            }
        }

        bool IsReached((int TileX, int TileY) of) => reached[((of.TileY - top) * Size) + of.TileX - left];

        (int TileX, int TileY)[] caches = cavern.MinerCachesOf(site.CellX, site.CellY).ToArray();
        caches.Length.Should().BeLessThanOrEqualTo(2);
        if (cavern.TryGetPocketGrandHall(site.CellX, site.CellY, out (int TileX, int TileY) boss, out (int TileX, int TileY) chest))
        {
            IsReached(chest).Should().BeTrue($"the chest of ({site.TileX}, {site.TileY}) is reached without a trap");
            foreach ((int TileX, int TileY) cache in caches)
            {
                Distance(cache, chest).Should().BeGreaterThanOrEqualTo(20);
                Distance(cache, boss).Should().BeGreaterThanOrEqualTo(20);
            }
        }

        foreach ((int TileX, int TileY) cache in caches)
        {
            IsReached(cache).Should().BeTrue($"the cache at {cache} is reached without a trap");
        }
    }

    private static double Distance((int X, int Y) a, (int X, int Y) b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));
}
