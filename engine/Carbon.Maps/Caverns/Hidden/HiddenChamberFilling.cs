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
/// What stands in a carved chamber (ADR-228 D11): the cracked wall in its mouth, three to five great rocks or veins of the
/// best ore of the band, and sometimes a miner's cache at its far end. Nothing worth having stands within two rows of the
/// wall, out of the reach of a charge set before it.
/// </summary>
internal static class HiddenChamberFilling
{
    public const int FewestStones = 3;
    public const int MostStones = 5;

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

        (int X, int Y)? cache = null;
        if (rng.NextInt(0, 100) < cacheChancePercent)
        {
            cache = chamber.At(0, HiddenChamberPlan.ChamberRow + chamber.Shape.Depth - 2);
        }

        MapPropKind kind = rng.NextInt(0, 2) == 0 ? MapPropKind.GreatRock : ores.ChamberOre;
        List<(int X, int Y)> spots = [];
        foreach ((int u, int v) in chamber.Shape.Tiles())
        {
            if (v >= FirstFilledRow)
            {
                spots.Add(chamber.At(u, v));
            }
        }

        int wanted = rng.NextInt(FewestStones, MostStones + 1);
        List<(int X, int Y)> taken = cache is { } chest ? [chest] : [];
        int placed = 0;
        while (placed < wanted && spots.Count > 0)
        {
            int at = rng.NextInt(0, spots.Count);
            (int X, int Y) spot = spots[at];
            spots.RemoveAt(at);
            if (IsCrowded(spot, taken))
            {
                continue;
            }

            taken.Add(spot);
            placed++;
            (int wx, int wy) = ToWorld(in site, spot);
            CavernSpot place = new(spot.X, spot.Y, wx, wy, NearWall: true, CavernChamberKind.OreAlcove);
            CavernStance stance = CavernStance.Draw(in place, tileSize, ref rng);
            CavernPropEntry stone = stance.Put(in place, kind, isSolid: true);
            if (kind == MapPropKind.GreatRock)
            {
                stone = stone with { Prop = stone.Prop with { Destructibility = GreatRockHardness.Of(ores.MinTier) } };
            }

            props.Add(stone);
        }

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

    // Nothing solid stands beside anything else, so that a way round each is left.
    private static bool IsCrowded((int X, int Y) spot, List<(int X, int Y)> taken)
    {
        foreach ((int x, int y) in taken)
        {
            if (Math.Max(Math.Abs(spot.X - x), Math.Abs(spot.Y - y)) < 2)
            {
                return true;
            }
        }

        return false;
    }

    private static (int X, int Y) ToWorld(in CaveEntranceSite site, (int X, int Y) tile) =>
        (site.TileX + tile.X - CavernPocketPlan.HalfExtent, site.TileY + tile.Y - CavernPocketPlan.HalfExtent);
}
