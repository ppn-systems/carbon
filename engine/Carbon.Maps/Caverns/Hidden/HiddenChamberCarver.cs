// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Carbon.Maps.Landmarks;
using Carbon.Primitives.Hashing;
using Carbon.Primitives.Random;

namespace Carbon.Maps.Caverns.Hidden;

/// <summary>
/// Opens a side chamber out of the rock of a finished mine (ADR-228 D11), after every other place is set. It takes only
/// solid rock with rock all round it, so no way that was there before leads through it: the one way in is its mouth, off a
/// floor tile that can be walked to from the ladder around everything solid.
/// </summary>
internal static class HiddenChamberCarver
{
    /// <summary>No wall stands nearer the ladder than this, in tiles.</summary>
    private const int LadderClearTiles = 20;

    /// <summary>No wall stands nearer a cache, the motherlode, the warden or his chest than this, in tiles.</summary>
    private const int PlacesClearTiles = 12;

    private const int Edge = 3;
    private const int ChanceDomain = 0x5EC0_17A1;

    private static readonly (int X, int Y)[] s_inward = [(0, -1), (-1, 0), (1, 0), (0, 1)];

    /// <summary>
    /// Carves the chamber of a mine that has one, opening its tiles on <paramref name="floor"/>. Tiles are counted from the
    /// pocket's corner.
    /// </summary>
    public static bool TryCarve(
        ulong pocketSeed,
        CavernFloor floor,
        in CaveEntranceSite site,
        int chancePercent,
        ReadOnlySpan<(int X, int Y)> places,
        IReadOnlySet<(int X, int Y)> solid,
        out CarvedHiddenChamber carved)
    {
        carved = default;
        if (SpatialHash.Hash(pocketSeed, ChanceDomain, 1) % 100UL >= (ulong)chancePercent)
        {
            return false;
        }

        DeterministicRandom rng = new(SpatialHash.Hash(pocketSeed, ChanceDomain, 2));
        HiddenChamberPlan drawn = new(rng.NextInt(1, 3), rng.NextInt(2, 4), rng.NextInt(2, 4), rng.NextInt(5, 7));
        CavernWays ways = CavernWays.Around(floor, (CavernPocketPlan.HalfExtent, CavernPocketPlan.HalfExtent + 1), solid);

        // The drawn shape first, then the smallest there is, with either mouth.
        Span<HiddenChamberPlan> shapes =
        [
            drawn,
            drawn with { Mouth = 3 - drawn.Mouth },
            new HiddenChamberPlan(1, 2, 2, 5),
        ];
        List<((int X, int Y) Front, (int X, int Y) Inward)> found = [];
        foreach (HiddenChamberPlan shape in shapes)
        {
            // A mouth that faces south shows its wall best, so such places are taken first.
            for (int facing = 0; facing < s_inward.Length && found.Count == 0; facing++)
            {
                FindPlaces(floor, in site, shape, s_inward[facing], places, solid, ways, found);
            }

            if (found.Count > 0)
            {
                ((int X, int Y) front, (int X, int Y) inward) = found[rng.NextInt(0, found.Count)];
                carved = Open(floor, shape, front, inward);
                return true;
            }
        }

        return false;
    }

    private static CarvedHiddenChamber Open(CavernFloor floor, HiddenChamberPlan shape, (int X, int Y) front, (int X, int Y) inward)
    {
        byte height = floor.HeightAt(front.X, front.Y);
        ImmutableArray<(int X, int Y)>.Builder wall = ImmutableArray.CreateBuilder<(int X, int Y)>(shape.Mouth);
        List<(int X, int Y)> behind = [];
        foreach ((int u, int v) in shape.Tiles())
        {
            (int x, int y) = At(front, inward, u, v);
            floor.Open(x, y, CavernChamberKind.OreAlcove);
            floor.SetHeight(x, y, height);
            if (v == 0)
            {
                wall.Add((x, y));
            }
            else
            {
                behind.Add((x, y));
            }
        }

        return new CarvedHiddenChamber(shape, front, inward, wall.ToImmutable(), behind);
    }

    // The tile u across and v into the rock, counted from the front tile of the mouth's first wall tile.
    internal static (int X, int Y) At((int X, int Y) front, (int X, int Y) inward, int u, int v) =>
        (front.X + (inward.X * (v + 1)) - (inward.Y * u), front.Y + (inward.Y * (v + 1)) + (inward.X * u));

    private static void FindPlaces(
        CavernFloor floor,
        in CaveEntranceSite site,
        HiddenChamberPlan shape,
        (int X, int Y) inward,
        ReadOnlySpan<(int X, int Y)> places,
        IReadOnlySet<(int X, int Y)> solid,
        CavernWays ways,
        List<((int X, int Y) Front, (int X, int Y) Inward)> found)
    {
        const int Grid = CavernPocketPlan.GridSize;
        for (int y = Edge; y < Grid - Edge; y++)
        {
            for (int x = Edge; x < Grid - Edge; x++)
            {
                (int X, int Y) front = (x, y);
                if (Fronts(floor, shape, front, inward, places, solid, ways) && FitsInRock(floor, in site, shape, front, inward))
                {
                    found.Add((front, inward));
                }
            }
        }
    }

    // Every tile before the mouth is level floor with nothing solid on it, walked to from the ladder and clear of places.
    private static bool Fronts(
        CavernFloor floor,
        HiddenChamberPlan shape,
        (int X, int Y) front,
        (int X, int Y) inward,
        ReadOnlySpan<(int X, int Y)> places,
        IReadOnlySet<(int X, int Y)> solid,
        CavernWays ways)
    {
        if (!floor.IsWalkable(front.X, front.Y) || DistanceSq(front, (CavernPocketPlan.HalfExtent, CavernPocketPlan.HalfExtent)) <
            LadderClearTiles * LadderClearTiles || floor.ChamberKindAt(front.X, front.Y) == CavernChamberKind.GrandHall)
        {
            return false;
        }

        byte height = floor.HeightAt(front.X, front.Y);
        for (int u = 0; u < shape.Mouth; u++)
        {
            (int x, int y) = At(front, inward, u, -1);
            (int backX, int backY) = At(front, inward, u, -2);
            if (!floor.IsWalkable(x, y) || !floor.IsWalkable(backX, backY) || solid.Contains((x, y)) || solid.Contains((backX, backY)) ||
                floor.HeightAt(x, y) != height || floor.HeightAt(backX, backY) != height || ways.StepsTo((x, y)) < 0)
            {
                return false;
            }
        }

        foreach ((int X, int Y) place in places)
        {
            if (DistanceSq(front, place) < PlacesClearTiles * PlacesClearTiles)
            {
                return false;
            }
        }

        return true;
    }

    // Each tile to open and all round it are rock, except what lies before the mouth; and all of it stays in the cell.
    private static bool FitsInRock(
        CavernFloor floor, in CaveEntranceSite site, HiddenChamberPlan shape, (int X, int Y) front, (int X, int Y) inward)
    {
        const int Grid = CavernPocketPlan.GridSize;
        foreach ((int u, int v) in shape.Tiles())
        {
            (int x, int y) = At(front, inward, u, v);
            if (x < Edge || y < Edge || x >= Grid - Edge || y >= Grid - Edge || floor.IsWalkable(x, y) ||
                CaveEntranceResolver.CellOfTile(
                    site.TileX + x - CavernPocketPlan.HalfExtent, site.TileY + y - CavernPocketPlan.HalfExtent) != (site.CellX, site.CellY))
            {
                return false;
            }

            for (int dv = v == 0 ? 0 : -1; dv <= 1; dv++)
            {
                for (int du = -1; du <= 1; du++)
                {
                    (int nx, int ny) = At(front, inward, u + du, v + dv);
                    if (floor.IsWalkable(nx, ny))
                    {
                        return false;
                    }
                }
            }
        }

        return true;
    }

    private static int DistanceSq((int X, int Y) a, (int X, int Y) b) => ((a.X - b.X) * (a.X - b.X)) + ((a.Y - b.Y) * (a.Y - b.Y));
}
