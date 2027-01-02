// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Numerics;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Data;
using Carbon.Primitives.Hashing;
using Carbon.Primitives.Random;

namespace Carbon.Maps.Caverns.Hidden;

/// <summary>
/// What stands in a carved chamber (ADR-228 D11): the cracked wall in its mouth and two to four stones, veins of the best
/// ore of the band; in about half the chambers one of them is a great rock instead, farther from the wall than any other.
/// Some chambers hold a miner's cache too. Two free tiles lie between any two stones, and nothing worth having stands
/// within two rows of the wall, out of the reach of a charge set before it.
/// </summary>
internal static class HiddenChamberFilling
{
    public const int FewestStones = 2;
    public const int MostStones = 4;

    /// <summary>How near two stones may stand, in tiles along either axis: two free tiles lie between them.</summary>
    public const int StoneSpacing = 3;

    private const int CacheSpacing = 2;
    private const int GreatRockChancePercent = 50;

    /// <summary>The first row, counted from the wall, that holds anything.</summary>
    public const int FirstFilledRow = 3;

    private const float WallRadius = 18f;
    private const int FillDomain = 0x0F11_0CA7;

    public static HiddenChamberSite Fill(
        ulong pocketSeed,
        in CarvedHiddenChamber chamber,
        in CaveEntranceSite site,
        MineOreTable ores,
        int cacheChancePercent,
        float tileSize,
        List<CavernPropEntry> props)
    {
        DeterministicRandom rng = new(SpatialHash.Hash(pocketSeed, FillDomain, 1));
        foreach ((int x, int y) in chamber.Wall)
        {
            (int wx, int wy) = ToWorld(in site, (x, y));
            Vector2 middle = new(TileSpace.Middle(wx, tileSize), TileSpace.Middle(wy, tileSize));
            CavernPropEntry block = CavernPropLook.Of(MapPropKind.CrackedWall).Put(
                wx, wy, MapPropKind.CrackedWall, middle.X, middle.Y, 1f, isSolid: true);
            props.Add(block with { Prop = block.Prop with { Radius = WallRadius, CollisionRadius = WallRadius } });
        }

        bool cached = rng.NextInt(0, 100) < cacheChancePercent;
        List<(int X, int Y)> spots = [];
        Dictionary<(int X, int Y), int> rows = [];
        foreach ((int u, int v) in chamber.Shape.Tiles())
        {
            if (v >= FirstFilledRow)
            {
                (int X, int Y) tile = chamber.At(u, v);
                spots.Add(tile);
                rows[tile] = v;
            }
        }

        int wanted = rng.NextInt(FewestStones, MostStones + 1);
        List<(int X, int Y)> stones = [];
        (int X, int Y)? great = rng.NextInt(0, 100) < GreatRockChancePercent ? PlaceForGreatRock(in chamber, spots, rows, ref rng) : null;
        if (great is { } rock)
        {
            stones.Add(rock);
            Stand(in site, rock, MapPropKind.GreatRock, ores.MinTier, tileSize, ref rng, props);
        }

        // Every vein stands nearer the wall than the great rock; the first of two leaves room for the second.
        List<(int X, int Y)> open = great is { } far ? spots.FindAll(spot => rows[spot] < rows[far]) : [.. spots];
        while (stones.Count < wanted && open.Count > 0)
        {
            int at = rng.NextInt(0, open.Count);
            (int X, int Y) spot = open[at];
            open.RemoveAt(at);
            if (IsCrowded(spot, stones, StoneSpacing) || (stones.Count == 0 && !spots.Exists(other => Apart(spot, other, StoneSpacing))))
            {
                continue;
            }

            stones.Add(spot);
            Stand(in site, spot, ores.ChamberOre, ores.MinTier, tileSize, ref rng, props);
        }

        (int X, int Y)? cache = cached ? PlaceForCache(spots, rows, stones, great, ref rng) : null;

        ImmutableArray<(int X, int Y)>.Builder wall = ImmutableArray.CreateBuilder<(int X, int Y)>(chamber.Wall.Length);
        foreach ((int X, int Y) tile in chamber.Wall)
        {
            wall.Add(ToWorld(in site, tile));
        }

        (int X, int Y)[] floor = new (int X, int Y)[chamber.Behind.Count];
        for (int i = 0; i < floor.Length; i++)
        {
            floor[i] = ToWorld(in site, chamber.Behind[i]);
        }

        return new HiddenChamberSite(wall.ToImmutable(), floor, cache is { } held ? ToWorld(in site, held) : null);
    }

    // The farthest tile from the wall that a vein can still stand nearer than. The picture of a great rock reaches a tile
    // north of it, so that tile is floor of the chamber too: it covers no wall.
    private static (int X, int Y)? PlaceForGreatRock(
        in CarvedHiddenChamber chamber, List<(int X, int Y)> spots, Dictionary<(int X, int Y), int> rows, ref DeterministicRandom rng)
    {
        List<(int X, int Y)> best = [];
        int farthest = 0;
        foreach ((int X, int Y) spot in spots)
        {
            if (rows[spot] < farthest || !chamber.Behind.Contains((spot.X, spot.Y - 1)) ||
                !spots.Exists(other => rows[other] < rows[spot] && Apart(spot, other, StoneSpacing)))
            {
                continue;
            }

            if (rows[spot] > farthest)
            {
                farthest = rows[spot];
                best.Clear();
            }

            best.Add(spot);
        }

        return best.Count > 0 ? best[rng.NextInt(0, best.Count)] : null;
    }

    // The farthest free tile from the wall that no stone's picture reaches.
    private static (int X, int Y)? PlaceForCache(
        List<(int X, int Y)> spots, Dictionary<(int X, int Y), int> rows, List<(int X, int Y)> stones, (int X, int Y)? great,
        ref DeterministicRandom rng)
    {
        List<(int X, int Y)> best = [];
        int farthest = 0;
        foreach ((int X, int Y) spot in spots)
        {
            if (rows[spot] < farthest || IsCrowded(spot, stones, CacheSpacing) ||
                (great is { } rock && !Apart(spot, rock, StoneSpacing)))
            {
                continue;
            }

            if (rows[spot] > farthest)
            {
                farthest = rows[spot];
                best.Clear();
            }

            best.Add(spot);
        }

        return best.Count > 0 ? best[rng.NextInt(0, best.Count)] : null;
    }

    private static void Stand(
        in CaveEntranceSite site, (int X, int Y) spot, MapPropKind kind, int tier, float tileSize, ref DeterministicRandom rng,
        List<CavernPropEntry> props)
    {
        (int wx, int wy) = ToWorld(in site, spot);
        CavernSpot place = new(spot.X, spot.Y, wx, wy, NearWall: true, CavernChamberKind.OreAlcove);
        CavernStance stance = CavernStance.Draw(in place, tileSize, ref rng);
        CavernPropEntry stone = stance.Put(in place, kind, isSolid: true);
        if (kind == MapPropKind.GreatRock)
        {
            stone = stone with { Prop = stone.Prop with { Destructibility = GreatRockHardness.Of(tier) } };
        }

        props.Add(stone);
    }

    private static bool Apart((int X, int Y) a, (int X, int Y) b, int spacing) =>
        Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)) >= spacing;

    private static bool IsCrowded((int X, int Y) spot, List<(int X, int Y)> taken, int spacing)
    {
        foreach ((int X, int Y) other in taken)
        {
            if (!Apart(spot, other, spacing))
            {
                return true;
            }
        }

        return false;
    }

    private static (int X, int Y) ToWorld(in CaveEntranceSite site, (int X, int Y) tile) =>
        (site.TileX + tile.X - CavernPocketPlan.HalfExtent, site.TileY + tile.Y - CavernPocketPlan.HalfExtent);
}
