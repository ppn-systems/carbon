// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Caverns;
using Carbon.Maps.Caverns.Hidden;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using System.Numerics;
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
    public void Chamber_HoldsTwoToFourStones_VeinsOfTheBestOreAndAtMostOneGreatRock_ApartAndOutOfAChargesReach()
    {
        int chambers = 0;
        int withRock = 0;
        int caches = 0;
        HashSet<int> counts = [];
        foreach (Pocket pocket in s_pockets.Value.Where(p => p.Plan.HiddenChamber is not null))
        {
            HiddenChamberSite chamber = pocket.Plan.HiddenChamber!;
            MineOreTable ores = MineCatalog.Shipped[MineCatalog.Shipped.KindOf(pocket.Site.SurfaceBiome)].OresAt(pocket.Site.ZoneTier);
            List<(MapPropKind Kind, int X, int Y)> inside = [.. pocket.Props
                .Select(p => (p.Type, X: TileSpace.TileOf(p.WorldPositionX, TileSize), Y: TileSpace.TileOf(p.WorldPositionY, TileSize)))
                .Where(p => chamber.Contains(p.X, p.Y))];
            string where = $"the chamber at {pocket.Site.TileX},{pocket.Site.TileY} of seed {pocket.Seed}";
            chambers++;
            counts.Add(inside.Count);

            inside.Count.Should().BeInRange(2, 4, where);
            inside.Should().OnlyContain(p => p.Kind == ores.ChamberOre || p.Kind == MapPropKind.GreatRock, where);
            inside.Should().Contain(p => p.Kind == ores.ChamberOre, where);
            List<(MapPropKind Kind, int X, int Y)> rocks = [.. inside.Where(p => p.Kind == MapPropKind.GreatRock)];
            rocks.Count.Should().BeLessThanOrEqualTo(1, where);

            for (int i = 0; i < inside.Count; i++)
            {
                for (int j = i + 1; j < inside.Count; j++)
                {
                    Between((inside[i].X, inside[i].Y), (inside[j].X, inside[j].Y)).Should().BeGreaterThanOrEqualTo(3, where);
                }
            }

            foreach ((int X, int Y) held in inside.Select(p => (p.X, p.Y)).Concat(chamber.Cache is { } chest ? [chest] : []))
            {
                chamber.Wall.Select(wall => Between(held, wall)).Should().OnlyContain(gap => gap >= 3, where);
            }

            if (rocks.Count == 1)
            {
                withRock++;
                (int X, int Y) rock = (rocks[0].X, rocks[0].Y);
                chamber.Floor.Should().Contain((rock.X, rock.Y - 1), $"its picture covers no wall in {where}");
                int rockDepth = FromWall(chamber, rock.X, rock.Y);
                inside.Where(p => p.Kind != MapPropKind.GreatRock).Select(p => FromWall(chamber, p.X, p.Y)).Should()
                    .OnlyContain(depth => depth < rockDepth, $"the great rock stands farthest in {where}");
                if (chamber.Cache is { } near)
                {
                    Between(near, rock).Should().BeGreaterThanOrEqualTo(3, where);
                }
            }

            if (chamber.Cache is { } cache)
            {
                caches++;
                inside.Select(p => Between((p.X, p.Y), cache)).Should().OnlyContain(gap => gap >= 2, where);
            }
        }

        counts.Should().BeEquivalentTo([2, 3, 4]);
        (withRock / (double)chambers).Should().BeInRange(0.4, 0.6);
        caches.Should().BePositive().And.BeLessThan(chambers / 2);
    }

    [Fact]
    public void AFallenWall_StaysDown_AfterItsChunkIsUnloaded_AndAfterARestart()
    {
        CavernWorldGenerator generator = new(1337UL, 0.0008f, TileSize);
        Pocket pocket = s_pockets.Value.First(p => p.Seed == 1337UL && p.Plan.HiddenChamber is not null);
        HiddenChamberSite chamber = pocket.Plan.HiddenChamber!;
        (int x, int y) = chamber.Wall[0];
        (int chunkX, int chunkY) = (Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y));
        ChunkWorld2D world = new(generator, tileSize: TileSize);
        _ = world.Chunks.GetOrCreate(chunkX, chunkY);
        HiddenChambers.IsClosed(world, chamber).Should().BeTrue();
        world.PropEdits.Strikes.TryDamagePropAt(x, y, 100_000f, toolHarvestTier: 3, respawnAtTick: 0UL, out _).Should().BeTrue();

        world.UpdateAroundPosition(new Vector2((chunkX + 40) * Chunk2D.Size * TileSize, 0f), chunkRadius: 1, evictionRadius: 1);

        world.Chunks.TryGet(chunkX, chunkY, out _).Should().BeFalse("the wall's chunk is away");
        HiddenChambers.IsClosed(world, chamber).Should().BeFalse("an opened chamber does not turn back into rock");
        world.TryGetDelta(chunkX, chunkY, out ChunkDelta? delta).Should().BeTrue();

        ChunkWorld2D restarted = new(generator, tileSize: TileSize);
        restarted.ImportDelta(ChunkDelta.Deserialize(delta!.Serialize(100UL), 0UL, StructureCatalog.LoadEmbedded())).Should().BeTrue();

        HiddenChambers.IsClosed(restarted, chamber).Should().BeFalse("before its chunk is there");
        restarted.Props.TryGetPropAt(x, y, out MapProp wall).Should().BeTrue();
        wall.Destructibility.IsDestroyed.Should().BeTrue("it is down when the chunk is made again");
        HiddenChambers.IsClosed(restarted, chamber).Should().BeFalse();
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

    private static int Between((int X, int Y) a, (int X, int Y) b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

    // How far into the rock a tile lies, along the way in from the wall to the neck behind it.
    private static int FromWall(HiddenChamberSite chamber, int x, int y)
    {
        (int wallX, int wallY) = chamber.Wall[0];
        (int neckX, int neckY) = chamber.Floor.First(f =>
            Math.Abs(f.TileX - wallX) + Math.Abs(f.TileY - wallY) == 1 && !chamber.Wall.Contains(f) &&
            (chamber.Wall.Length == 1 || ((f.TileX - wallX) * (chamber.Wall[1].TileX - wallX)) + ((f.TileY - wallY) * (chamber.Wall[1].TileY - wallY)) == 0));
        return ((x - wallX) * (neckX - wallX)) + ((y - wallY) * (neckY - wallY));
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
