// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Maps.Caverns;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>ADR-228 D1, D4: great rocks lie among the ore of a mine, as hard as the place, and close no way.</summary>
public sealed class GreatRockPlacingTests
{
    private const float TileSize = 32f;
    private const ulong Seed = 1337UL;

    [Fact]
    public void EveryBandOfEveryMine_GivesGreatRocksTheShareTakenFromItsBoulders()
    {
        foreach (MineRow row in MineCatalog.Shipped.Rows)
        {
            foreach (MineOreTable band in row.Bands)
            {
                float rock = Share(band, MapPropKind.GreatRock);
                float boulder = Share(band, MapPropKind.Boulder);

                rock.Should().BeGreaterThan(0f, $"{row.Kind} from tier {band.MinTier}");
                (rock / (rock + boulder)).Should().BeApproximately(
                    4f / (band.MinTier >= 3 ? 12f : 14f), 0.001f, $"{row.Kind} from tier {band.MinTier}");
            }
        }
    }

    [Fact]
    public void Pockets_MakeGreatRocksAsHardAsTheirBand()
    {
        HashSet<(float Durability, byte Tier)> seen = [];
        foreach ((CaveEntranceSite site, _, List<MapProp> props) in Pockets())
        {
            (float durability, byte tier) = site.ZoneTier >= 3 ? (4600f, (byte)4) : site.ZoneTier >= 1 ? (3600f, (byte)3) : (1640f, (byte)2);
            foreach (MapProp rock in props.Where(p => p.Type == MapPropKind.GreatRock))
            {
                rock.Destructibility.MaxDurability.Should().Be(durability, $"tier {site.ZoneTier}");
                rock.Destructibility.HarvestTier.Should().Be(tier);
                rock.IsSolid.Should().BeTrue();
                _ = seen.Add((durability, tier));
            }
        }

        seen.Should().NotBeEmpty();
    }

    [Fact]
    public void Pockets_NoFloorIsCutOffByAGreatRock()
    {
        int rocks = 0;
        foreach ((CaveEntranceSite site, CavernPocketPlan plan, List<MapProp> props) in Pockets())
        {
            HashSet<(int, int)> stones = Tiles(props, p => p.Type == MapPropKind.GreatRock);
            HashSet<(int, int)> others = Tiles(props, p => p.IsSolid && p.Type != MapPropKind.GreatRock);
            HashSet<(int, int)> without = Reach(plan, in site, others);
            without.ExceptWith(stones);

            rocks += stones.Count;
            others.UnionWith(stones);
            Reach(plan, in site, others).Should().BeEquivalentTo(without, $"a rock at {site.TileX},{site.TileY} stands in no way");
        }

        rocks.Should().BePositive();
    }

    private static float Share(MineOreTable band, MapPropKind ore)
    {
        int at = band.Ores.IndexOf(ore);
        return at < 0 ? 0f : band.Shares[at];
    }

    private static HashSet<(int, int)> Tiles(List<MapProp> props, Func<MapProp, bool> which) =>
        [.. props.Where(which).Select(p => (TileSpace.TileOf(p.WorldPositionX, TileSize), TileSpace.TileOf(p.WorldPositionY, TileSize)))];

    // The floor reached from the foot of the ladder, going around what is solid.
    private static HashSet<(int, int)> Reach(CavernPocketPlan plan, in CaveEntranceSite site, HashSet<(int, int)> solid)
    {
        (int X, int Y) start = (site.TileX, site.TileY + 1);
        HashSet<(int, int)> reached = [start];
        Queue<(int X, int Y)> open = new([start]);
        while (open.TryDequeue(out (int X, int Y) at))
        {
            foreach ((int x, int y) in new[] { (at.X - 1, at.Y), (at.X + 1, at.Y), (at.X, at.Y - 1), (at.X, at.Y + 1) })
            {
                if (plan.TrySampleTile(x, y, out MapTile tile) && !tile.IsSolid && !solid.Contains((x, y)) && reached.Add((x, y)))
                {
                    open.Enqueue((x, y));
                }
            }
        }

        return reached;
    }

    private static IEnumerable<(CaveEntranceSite Site, CavernPocketPlan Plan, List<MapProp> Props)> Pockets()
    {
        CavernWorldGenerator generator = new(Seed);
        int found = 0;
        for (int cy = -6; cy <= 6 && found < 40; cy++)
        {
            for (int cx = -6; cx <= 6 && found < 40; cx++)
            {
                CaveEntranceSite site = generator.Caves.GetCell(cx, cy);
                if (!site.Exists)
                {
                    continue;
                }

                found++;
                CavernPocketPlan plan = CavernPocketPlan.Build(Seed, in site, TileSize, MineCatalog.Shipped);
                List<MapProp> props = [];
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
                        props.AddRange(chunk.Props);
                    }
                }

                yield return (site, plan, props);
            }
        }
    }
}
