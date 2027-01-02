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
/// What is there to gather beside the ways of the underworld (ADR-227 D11): the ores a mine of the same strength holds,
/// the material of the region and, in the Crystal Forest, rough gems. A function of the seed, the tile and its ground.
/// Reading it allocates nothing.
/// </summary>
internal static class UnderworldVeins
{
    /// <summary>How far beyond the widest a way can be a vein still stands beside it, in tiles.</summary>
    public const float Beside = 5f;

    // Of ten thousand tiles that can take a vein: as many veins for the floor of a way as a mine has for its floor.
    private const int Chance = 800;
    private const ulong Salt = 0x2F8C61A4D97E3B15UL;
    private const uint StarfallOneIn = 10;

    // Shares of the veins by the tier of the tile: little of a region's own near the start, and no gems there at all.
    private static readonly int[] s_materialPercent = [4, 31, 32, 32];
    private static readonly int[] s_gemPercent = [0, 8, 10, 22];

    /// <summary>Gets what can be gathered on a tile.</summary>
    /// <param name="seed">World seed.</param>
    /// <param name="tileX">World tile X.</param>
    /// <param name="tileY">World tile Y.</param>
    /// <param name="tile">Its ground.</param>
    /// <param name="ground">The ground around it.</param>
    /// <param name="tileSize">World units per tile.</param>
    /// <param name="mines">The kinds of mine.</param>
    /// <param name="prop">The vein.</param>
    /// <returns><see langword="false"/> where there is none; never on a way.</returns>
    public static bool TryPlace(
        ulong seed, int tileX, int tileY, in UnderworldTile tile, UnderworldGround ground, float tileSize, MineCatalog mines,
        out MapProp prop)
    {
        prop = default;
        if (tile.Soil != UnderworldSoil.Floor || (tileX & 1) != 0 || (tileY & 1) != 0)
        {
            return false;
        }

        ulong hash = SpatialHash.Hash(seed ^ Salt, tileX, tileY);
        if (hash % 10000UL >= Chance || !ground.IsBesideWay(tileX, tileY, Beside))
        {
            return false;
        }

        MapPropKind kind = KindAt(seed, tileX, tileY, tile.Region, (hash >> 16) % 100UL, (hash >> 40) % 10000UL / 10000f, mines);
        float scale = 0.9f + ((hash >> 56) % 21UL * 0.01f);
        Vector2 at = new((tileX + 0.5f) * tileSize, (tileY + 0.5f) * tileSize);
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

    private static MapPropKind KindAt(
        ulong seed, int tileX, int tileY, UnderworldRegion region, ulong share, float pick, MineCatalog mines)
    {
        int tier = Math.Min((int)ZoneProgression.GetZoneTier(seed, tileX, tileY), MineCatalog.LastTier);
        int material = s_materialPercent[tier];
        if (share < (ulong)material)
        {
            return MaterialOf(region);
        }

        if (region == UnderworldRegion.CrystalForest && share < (ulong)(material + s_gemPercent[tier]))
        {
            return MapPropKind.GeodeBoulder;
        }

        return BiomePropResolver.IsStarfallBand(tileX, tileY) && SpatialHash.Hash32(seed, tileX, tileY, 0x57A2UL) % StarfallOneIn == 0
            ? MapPropKind.StarfallVein
            : mines[MineOf(region)].OresAt(tier).Pick(pick);
    }

    // A bed of caps is walked through, as the mushrooms of a mine are.
    private static bool IsSolid(MapPropKind kind) => kind != MapPropKind.GlowcapBed;
}
