// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Caverns;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Maps.Topography;
using Carbon.Primitives.Hashing;

namespace Carbon.Maps.Underworld;

/// <summary>
/// What is there to gather in the underworld (ADR-227 D11): the ores a mine of the same strength holds, in small groups
/// with empty ground between them, and among them the material of the region and, in the Crystal Forest, rough gems. The
/// world has no edge, so the groups stand thinner than in a mine. A function of the seed, the tile and its ground.
/// Reading it allocates nothing.
/// </summary>
internal static class UnderworldVeins
{
    // A square of this many tiles holds one group, which drifts a few tiles, so that empty ground lies between two groups.
    // Each row of squares is shifted against the next, so that the groups do not stand in columns.
    // A window of one screen, 32 by 18 tiles, meets at most two groups in each of two rows, so 16 veins at most; the
    // sampled worlds show no more than 10.
    private const int Cell = 19;
    private const int Drift = 3;
    private const int Shift = 7;

    // A group spreads over this many tiles a side.
    private const int Spread = 4;
    private const int RockRerolls = 4;
    private const ulong Salt = 0x2F8C61A4D97E3B15UL;
    private const ulong KindSalt = 0x9A1D4C07E6B2F853UL;
    private const uint StarfallOneIn = 10;

    // The places of a group's veins inside its spread; two veins never touch.
    private static readonly (int X, int Y)[] s_places = [(0, 0), (2, 1), (0, 3), (3, 3)];

    // Shares of the veins by the tier of the tile: little of a region's own near the start, and no gems there at all.
    private static readonly int[] s_materialPercent = [5, 15, 20, 20];
    private static readonly int[] s_gemPercent = [0, 8, 10, 15];

    /// <summary>Gets what can be gathered on a tile.</summary>
    /// <param name="seed">World seed.</param>
    /// <param name="tileX">World tile X.</param>
    /// <param name="tileY">World tile Y.</param>
    /// <param name="tile">Its ground.</param>
    /// <param name="tileSize">World units per tile.</param>
    /// <param name="prop">The vein.</param>
    /// <returns><see langword="false"/> where there is none; never on a way.</returns>
    public static bool TryPlace(ulong seed, int tileX, int tileY, in UnderworldTile tile, float tileSize, out MapProp prop)
    {
        prop = default;
        if (tile.Soil != UnderworldSoil.Floor || !IsInGroup(seed, tileX, tileY))
        {
            return false;
        }

        ulong hash = SpatialHash.Hash(seed ^ KindSalt, tileX, tileY);
        MapPropKind kind = KindAt(seed, tileX, tileY, tile.Region, hash);
        float scale = 0.9f + ((hash >> 56) % 21UL * 0.01f);
        Vector2 at = new(TileSpace.Middle(tileX, tileSize), TileSpace.Middle(tileY, tileSize));
        prop = CavernPropLook.Of(kind).Put(tileX, tileY, kind, at.X, at.Y, scale, IsSolid(kind)).Prop;
        return true;
    }

    /// <summary>Gets the material of a region's own.</summary>
    public static MapPropKind MaterialOf(UnderworldRegion region) => region switch
    {
        UnderworldRegion.GlowcapForest => MapPropKind.GlowcapBed,
        UnderworldRegion.SunlessShore => MapPropKind.PearlClam,
        UnderworldRegion.CrystalForest => MapPropKind.ResonantVein,
        UnderworldRegion.SeaOfFire => MapPropKind.SlagheartVein,
        _ => MapPropKind.GlowcapBed,
    };

    /// <summary>Gets the kind of mine whose ores a region's veins are.</summary>
    public static MineKind MineOf(UnderworldRegion region) => region switch
    {
        UnderworldRegion.GlowcapForest => MineKind.Bog,
        UnderworldRegion.SunlessShore => MineKind.Stone,
        UnderworldRegion.CrystalForest => MineKind.Frost,
        UnderworldRegion.SeaOfFire => MineKind.Ember,
        _ => MineKind.Stone,
    };

    // Whether the tile is one of the two to four of its square's group.
    private static bool IsInGroup(ulong seed, int tileX, int tileY)
    {
        int cellY = (int)MathF.Floor((float)tileY / Cell);
        int shifted = tileX - (cellY * Shift);
        int cellX = (int)MathF.Floor((float)shifted / Cell);
        ulong hash = SpatialHash.Hash(seed ^ Salt, cellX, cellY);
        int x = shifted - (cellX * Cell) - (int)((hash >> 8) % Drift);
        int y = tileY - (cellY * Cell) - (int)((hash >> 24) % Drift);
        bool mirrored = (hash & (1UL << 40)) != 0UL;
        int count = 2 + (int)((hash >> 48) % 3UL);
        for (int i = 0; i < count; i++)
        {
            (int placeX, int placeY) = s_places[i];
            if (x == (mirrored ? Spread - 1 - placeX : placeX) && y == placeY)
            {
                return true;
            }
        }

        return false;
    }

    private static MapPropKind KindAt(ulong seed, int tileX, int tileY, UnderworldRegion region, ulong hash)
    {
        int tier = Math.Min((int)ZoneProgression.GetZoneTier(seed, tileX, tileY), MineCatalog.LastTier);
        int share = (int)(hash % 100UL);
        int material = s_materialPercent[tier];
        if (share < material)
        {
            return MaterialOf(region);
        }

        if (region == UnderworldRegion.CrystalForest && share < material + s_gemPercent[tier])
        {
            return MapPropKind.GeodeBoulder;
        }

        if (BiomePropResolver.IsStarfallBand(tileX, tileY) && SpatialHash.Hash32(seed, tileX, tileY, 0x57A2UL) % StarfallOneIn == 0)
        {
            return MapPropKind.StarfallVein;
        }

        return OreOf(region, tier, hash >> 8);
    }

    // The mine's rows hold rocks as well; those are not veins, so another roll is taken.
    private static MapPropKind OreOf(UnderworldRegion region, int tier, ulong rolls)
    {
        MineOreTable ores = MineCatalog.Shipped[MineOf(region)].OresAt(tier);
        for (int i = 0; i < RockRerolls; i++)
        {
            MapPropKind kind = ores.Pick((rolls >> (i * 14)) % 10000UL / 10000f);
            if (kind is not (MapPropKind.Boulder or MapPropKind.BasaltPillar))
            {
                return kind;
            }
        }

        return MapPropKind.CoalDeposit;
    }

    // A bed of caps is walked through, as the mushrooms of a mine are.
    private static bool IsSolid(MapPropKind kind) => kind != MapPropKind.GlowcapBed;
}
