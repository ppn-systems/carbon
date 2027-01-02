// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Maps.Caverns;
using Carbon.Maps.Caverns.Hidden;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>ADR-228 D11: a cracked wall closes a side chamber that holds more than the ground outside, and nothing else.</summary>
public sealed class HiddenChamberTests
{
    private const float TileSize = 32f;

    private static readonly ulong[] s_seeds = [1UL, 7UL, 99UL, 1337UL, 4242UL, 90210UL, 123456789UL, 0xC0FFEEUL];

    private static readonly Lazy<IReadOnlyList<Pocket>> s_pockets = new(Build);

    [Fact]
    public void Mines_AboutTwoInFiveHaveAChamber_MoreInTheDeeperBands()
    {
        static double Share(int lowest, int highest)
        {
            List<Pocket> band = [.. s_pockets.Value.Where(p => p.Site.ZoneTier >= lowest && p.Site.ZoneTier <= highest)];
            band.Should().HaveCountGreaterThan(40, $"tiers {lowest} to {highest} need mines to judge");
            return band.Count(p => p.Plan.HiddenChamber is not null) / (double)band.Count;
        }

        double all = s_pockets.Value.Count(p => p.Plan.HiddenChamber is not null) / (double)s_pockets.Value.Count;

        all.Should().BeInRange(0.32, 0.5);
        Share(0, 0).Should().BeLessThan(Share(1, 2));
        Share(1, 2).Should().BeLessThan(Share(3, 3));
    }

    [Fact]
    public void Chamber_MouthIsOneOrTwoTilesOfCrackedWall_AndNoOtherWallIsCracked()
    {
        foreach (Pocket pocket in s_pockets.Value)
        {
            HashSet<(int, int)> cracked = pocket.Tiles(p => p.Type == MapPropKind.CrackedWall);
            if (pocket.Plan.HiddenChamber is not { } chamber)
            {
                cracked.Should().BeEmpty();
                continue;
            }

            chamber.Wall.Length.Should().BeInRange(1, 2);
            cracked.Should().BeEquivalentTo(chamber.Wall);
            foreach (MapProp wall in pocket.Props.Where(p => p.Type == MapPropKind.CrackedWall))
            {
                wall.IsSolid.Should().BeTrue();
                wall.Destructibility.HarvestTier.Should().Be(3);
            }
        }
    }

    [Fact]
    public void Chamber_IsReachedOnceItsWallIsGone_AndNotBefore()
    {
        int judged = 0;
        foreach (Pocket pocket in s_pockets.Value.Where(p => p.Plan.HiddenChamber is not null))
        {
            HiddenChamberSite chamber = pocket.Plan.HiddenChamber!;
            HashSet<(int, int)> solid = pocket.Tiles(p => p.IsSolid);
            HashSet<(int, int)> closed = pocket.Reach(solid);
            solid.ExceptWith(chamber.Wall);
            HashSet<(int, int)> opened = pocket.Reach(solid);

            closed.Overlaps(chamber.Floor).Should().BeFalse($"the wall closes the chamber at {pocket.Site.TileX},{pocket.Site.TileY}");

            // What stands inside is broken by pick or stepped round, so every other tile of the chamber is walked to.
            IEnumerable<(int, int)> free = chamber.Floor.Where(t => !solid.Contains(t) && t != chamber.Cache);
            opened.Should().Contain(free, $"the chamber at {pocket.Site.TileX},{pocket.Site.TileY} opens");
            judged++;
        }

        judged.Should().BeGreaterThan(100);
    }

    [Fact]
    public void Chamber_NothingThatMattersLiesBehindAWall()
    {
        foreach (Pocket pocket in s_pockets.Value.Where(p => p.Plan.HiddenChamber is not null))
        {
            CavernPocketPlan plan = pocket.Plan;
            HiddenChamberSite chamber = plan.HiddenChamber!;
            List<(int, int)> matters = [(pocket.Site.TileX, pocket.Site.TileY), (pocket.Site.TileX, pocket.Site.TileY + 1)];
            matters.AddRange(plan.MinerCaches.ToArray());
            if (plan.HasGrandHall)
            {
                matters.Add(plan.GrandHallBossTile);
                matters.Add(plan.GrandHallChestTile);
            }

            if (plan.Motherlode is { } lode)
            {
                matters.Add((lode.TileX, lode.TileY));
            }

            matters.Should().NotContain(t => chamber.Contains(t.Item1, t.Item2) || chamber.Wall.Contains(t));

            // The chamber was rock: with it filled in again, the ladder reaches as much as it does with the wall standing.
            HashSet<(int, int)> solid = pocket.Tiles(p => p.IsSolid);
            HashSet<(int, int)> standing = pocket.Reach(solid);
            solid.UnionWith(chamber.Floor);
            pocket.Reach(solid).Should().BeEquivalentTo(standing, $"no way leads through the chamber at {pocket.Site.TileX},{pocket.Site.TileY}");
        }
    }

    [Fact]
    public void Chamber_HoldsThreeToFiveRocksOrBestVeins_OutOfTheReachOfAChargeAtTheWall()
    {
        int rocks = 0;
        int veins = 0;
        int caches = 0;
        foreach (Pocket pocket in s_pockets.Value.Where(p => p.Plan.HiddenChamber is not null))
        {
            HiddenChamberSite chamber = pocket.Plan.HiddenChamber!;
            MineOreTable ores = MineCatalog.Shipped[MineCatalog.Shipped.KindOf(pocket.Site.SurfaceBiome)].OresAt(pocket.Site.ZoneTier);
            List<MapProp> inside = [.. pocket.Props.Where(p => chamber.Contains(
                TileSpace.TileOf(p.WorldPositionX, TileSize), TileSpace.TileOf(p.WorldPositionY, TileSize)))];

            inside.Count.Should().BeInRange(3, 5, $"the chamber at {pocket.Site.TileX},{pocket.Site.TileY}");
            inside.Select(p => p.Type).Distinct().Should().ContainSingle();
            inside[0].Type.Should().BeOneOf(MapPropKind.GreatRock, ores.ChamberOre);
            rocks += inside[0].Type == MapPropKind.GreatRock ? 1 : 0;
            veins += inside[0].Type == ores.ChamberOre ? 1 : 0;
            caches += chamber.Cache is null ? 0 : 1;

            IEnumerable<(int X, int Y)> held = inside
                .Select(p => (TileSpace.TileOf(p.WorldPositionX, TileSize), TileSpace.TileOf(p.WorldPositionY, TileSize)))
                .Concat(chamber.Cache is { } cache ? [cache] : []);
            foreach ((int x, int y) in held)
            {
                foreach ((int wx, int wy) in chamber.Wall)
                {
                    Math.Max(Math.Abs(x - wx), Math.Abs(y - wy)).Should().BeGreaterThanOrEqualTo(3);
                }
            }
        }

        rocks.Should().BePositive();
        veins.Should().BePositive();
        caches.Should().BePositive().And.BeLessThan(rocks + veins);
    }

    [Fact]
    public void Chamber_IsDrawnAlikeFromTheSameSeed()
    {
        Pocket pocket = s_pockets.Value.First(p => p.Plan.HiddenChamber is not null);

        HiddenChamberSite again = CavernPocketPlan.Build(pocket.Seed, pocket.Site, TileSize, MineCatalog.Shipped).HiddenChamber!;

        again.Wall.Should().Equal(pocket.Plan.HiddenChamber!.Wall);
        again.Floor.Should().Equal(pocket.Plan.HiddenChamber.Floor);
        again.Cache.Should().Be(pocket.Plan.HiddenChamber.Cache);
    }

    [Fact]
    public void World_HidesTheFloorBehindAWall_UntilTheWallIsBroken()
    {
        Pocket pocket = s_pockets.Value.First(p => p.Seed == 1337UL && p.Plan.HiddenChamber is not null);
        HiddenChamberSite chamber = pocket.Plan.HiddenChamber!;
        CavernWorldGenerator generator = new(pocket.Seed);
        ChunkWorld2D world = new(generator);
        (int x, int y) = chamber.Floor[0];

        foreach ((int wx, int wy) in chamber.Wall)
        {
            _ = world.Chunks.GetOrCreate(Chunk2D.ToChunkCoord(wx), Chunk2D.ToChunkCoord(wy));
        }

        HiddenChambers.Hides(world, x, y).Should().BeTrue();
        HiddenChambers.Hides(world, pocket.Site.TileX, pocket.Site.TileY).Should().BeFalse();

        (int tx, int ty) = chamber.Wall[0];
        world.PropEdits.Strikes.TryDamagePropAt(tx, ty, 100_000f, toolHarvestTier: 3, respawnAtTick: 0UL, out _).Should().BeTrue();

        HiddenChambers.Hides(world, x, y).Should().BeFalse("one broken tile of the wall opens the chamber");
    }

    private static List<Pocket> Build()
    {
        List<Pocket> pockets = [];
        foreach (ulong seed in s_seeds)
        {
            CavernWorldGenerator generator = new(seed);
            Dictionary<int, int> taken = [];
            for (int cy = -12; cy <= 12; cy++)
            {
                for (int cx = -12; cx <= 12; cx++)
                {
                    CaveEntranceSite site = generator.Caves.GetCell(cx, cy);

                    // Forty mines of each tier of each seed are enough to judge by.
                    if (!site.Exists || (taken.TryGetValue(site.ZoneTier, out int had) && had >= 40))
                    {
                        continue;
                    }

                    taken[site.ZoneTier] = had + 1;
                    pockets.Add(new Pocket(seed, site, CavernPocketPlan.Build(seed, in site, TileSize, MineCatalog.Shipped)));
                }
            }
        }

        return pockets;
    }

    private sealed class Pocket
    {
        public Pocket(ulong seed, CaveEntranceSite site, CavernPocketPlan plan)
        {
            this.Seed = seed;
            this.Site = site;
            this.Plan = plan;
            int minX = Chunk2D.ToChunkCoord(site.TileX - CavernPocketPlan.HalfExtent);
            int maxX = Chunk2D.ToChunkCoord(site.TileX + CavernPocketPlan.HalfExtent - 1);
            int minY = Chunk2D.ToChunkCoord(site.TileY - CavernPocketPlan.HalfExtent);
            int maxY = Chunk2D.ToChunkCoord(site.TileY + CavernPocketPlan.HalfExtent - 1);
            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    Chunk2D chunk = new(x, y);
                    plan.CopyPropsForChunk(chunk, x, y);
                    this.Props.AddRange(chunk.Props);
                }
            }
        }

        public ulong Seed { get; }

        public CaveEntranceSite Site { get; }

        public CavernPocketPlan Plan { get; }

        public List<MapProp> Props { get; } = [];

        public HashSet<(int, int)> Tiles(Func<MapProp, bool> which) =>
            [.. this.Props.Where(which).Select(p => (TileSpace.TileOf(p.WorldPositionX, TileSize), TileSpace.TileOf(p.WorldPositionY, TileSize)))];

        // The floor reached from the foot of the ladder, going round what is solid.
        public HashSet<(int, int)> Reach(HashSet<(int, int)> solid)
        {
            (int X, int Y) start = (this.Site.TileX, this.Site.TileY + 1);
            HashSet<(int, int)> reached = [start];
            Queue<(int X, int Y)> open = new([start]);
            while (open.TryDequeue(out (int X, int Y) at))
            {
                foreach ((int x, int y) in new[] { (at.X - 1, at.Y), (at.X + 1, at.Y), (at.X, at.Y - 1), (at.X, at.Y + 1) })
                {
                    if (this.Plan.TrySampleTile(x, y, out MapTile tile) && !tile.IsSolid && !solid.Contains((x, y)) && reached.Add((x, y)))
                    {
                        open.Enqueue((x, y));
                    }
                }
            }

            return reached;
        }
    }
}
