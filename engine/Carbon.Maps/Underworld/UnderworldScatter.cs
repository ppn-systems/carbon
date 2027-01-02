// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Caverns;
using Carbon.Maps.Data;
using Carbon.Primitives.Hashing;
using Carbon.Primitives.Math;

namespace Carbon.Maps.Underworld;

/// <summary>
/// What stands on a tile of the underworld: mostly stone, and plants only here and there but in the Glowcap Forest
/// (ADR-227 D6). Things stand in groves with open floor between them, so that near and far can be told apart, and what
/// loves water stands beside it. A function of the seed, the tile and the ground. Reading it allocates nothing.
/// </summary>
internal static class UnderworldScatter
{
    private const ulong Salt = 0x7B3E9D51C6A2F048UL;
    private const ulong GroveSalt = 0x1D6A8F40B93E25C7UL;
    private const ulong BankSalt = 0x9C4E17B2D05A6F83UL;

    // The side of a grove's lattice in tiles, and how much a tile of a grove and of the floor between two hold.
    private const int GroveSpan = 11;
    private const float GroveLine = 0.58f;
    private const float OpenLine = 0.44f;
    private const float InGrove = 3f;
    private const float InOpen = 0.25f;

    // The chance in ten thousand that a tile beside water holds what grows or washes up there, and how far off it may be.
    private const int BankChance = 900;
    private const int BankTiles = 2;

    // Chances in ten thousand of a tile.
    private static readonly Share[] s_glowcap =
    [
        new(MapPropKind.GiantGlowcap, 20, true),
        new(MapPropKind.MossyBoulder, 50, true),
        new(MapPropKind.SporePods, 60, false),
        new(MapPropKind.DripstoneCluster, 30, true),
        new(MapPropKind.MushroomCluster, 80, false),
        new(MapPropKind.LooseStones, 60, false),
    ];

    private static readonly Share[] s_shore =
    [
        new(MapPropKind.DrownedPillar, 10, true),
        new(MapPropKind.LightReeds, 25, false),
        new(MapPropKind.WaveWornRock, 50, true),
        new(MapPropKind.ShellHeap, 30, false),
        new(MapPropKind.Boulder, 50, true),
        new(MapPropKind.LooseStones, 70, false),
    ];

    private static readonly Share[] s_crystal =
    [
        new(MapPropKind.CrystalSpire, 20, true),
        new(MapPropKind.CrystalFan, 65, true),
        new(MapPropKind.SingingShards, 20, false),
        new(MapPropKind.DripstoneCluster, 70, true),
        new(MapPropKind.Boulder, 50, true),
        new(MapPropKind.LooseStones, 40, false),
    ];

    private static readonly Share[] s_fire =
    [
        new(MapPropKind.CinderChimney, 15, true),
        new(MapPropKind.ObsidianBlades, 35, true),
        new(MapPropKind.CooledFlow, 30, false),
        new(MapPropKind.EmberGeode, 15, true),
        new(MapPropKind.BasaltShards, 50, false),
        new(MapPropKind.Boulder, 60, true),
        new(MapPropKind.LooseStones, 50, false),
    ];

    /// <summary>Gets what stands on a tile.</summary>
    /// <param name="seed">World seed.</param>
    /// <param name="tileX">World tile X.</param>
    /// <param name="tileY">World tile Y.</param>
    /// <param name="tile">Its ground.</param>
    /// <param name="tileSize">World units per tile.</param>
    /// <param name="prop">What stands there.</param>
    /// <param name="ground">The ground round it, asked only where something may stand by water.</param>
    /// <returns><see langword="false"/> for a bare tile; rock, water and lava are always bare.</returns>
    public static bool TryPlace(
        ulong seed, int tileX, int tileY, in UnderworldTile tile, float tileSize, UnderworldGround ground, out MapProp prop)
    {
        prop = default;
        if (tile.Soil is not (UnderworldSoil.Floor or UnderworldSoil.Way))
        {
            return false;
        }

        ulong hash = SpatialHash.Hash(seed ^ Salt, tileX, tileY);
        if (TryPlaceByWater(seed, tileX, tileY, in tile, tileSize, ground, out prop))
        {
            return true;
        }

        float grove = GroveAt(seed, tileX, tileY);
        float thickness = grove > GroveLine ? InGrove : grove < OpenLine ? InOpen : 1f;
        int roll = (int)(hash % 10000UL / thickness);
        foreach (Share share in SharesOf(tile.Region))
        {
            roll -= share.Chance;
            if (roll >= 0)
            {
                continue;
            }

            // Nothing solid ever stands on a way.
            if (share.IsSolid && tile.Soil == UnderworldSoil.Way)
            {
                return false;
            }

            prop = Stand(share.Kind, share.IsSolid, tileX, tileY, tileSize, hash);
            return true;
        }

        return false;
    }

    private static MapProp Stand(MapPropKind kind, bool solid, int tileX, int tileY, float tileSize, ulong hash)
    {
        float scale = 0.85f + ((hash >> 20) % 31UL * 0.01f);
        Vector2 at = TileSpace.Middle(tileX, tileY, tileSize) +
            new Vector2((int)((hash >> 32) % 9UL) - 4, (int)((hash >> 44) % 9UL) - 4);
        return CavernPropLook.Of(kind).Put(tileX, tileY, kind, at.X, at.Y, scale, solid).Prop;
    }

    // Reeds of light and heaps of shell along the water of the shore, pods and caps along the lakes of the forest. None of
    // them on a way or a landing.
    internal static bool TryPlaceByWater(
        ulong seed, int tileX, int tileY, in UnderworldTile tile, float tileSize, UnderworldGround ground, out MapProp prop)
    {
        prop = default;
        UnderworldRegion region = tile.Region;
        if (tile.Soil != UnderworldSoil.Floor ||
            region is not (UnderworldRegion.SunlessShore or UnderworldRegion.GlowcapForest) ||
            SpatialHash.Hash(seed ^ BankSalt, tileX, tileY) % 10000UL >= BankChance ||
            !IsByWater(ground, tileX, tileY))
        {
            return false;
        }

        bool shore = region == UnderworldRegion.SunlessShore;
        MapPropKind tall = shore ? MapPropKind.LightReeds : MapPropKind.SporePods;
        MapPropKind low = shore ? MapPropKind.ShellHeap : MapPropKind.MushroomCluster;
        ulong hash = SpatialHash.Hash(seed ^ Salt, tileX, tileY);
        MapPropKind kind = (hash >> 52) % 3UL == 0UL ? low : tall;
        prop = Stand(kind, solid: false, tileX, tileY, tileSize, hash);
        return true;
    }

    private static bool IsByWater(UnderworldGround ground, int tileX, int tileY) =>
        IsWater(ground, tileX + BankTiles, tileY) || IsWater(ground, tileX - BankTiles, tileY) ||
        IsWater(ground, tileX, tileY + BankTiles) || IsWater(ground, tileX, tileY - BankTiles);

    private static bool IsWater(UnderworldGround ground, int tileX, int tileY) =>
        ground.SampleTile(tileX, tileY).Soil is UnderworldSoil.ShallowWater or UnderworldSoil.DeepWater;

    // A calm value noise over the tiles, 0..1: high in a grove.
    private static float GroveAt(ulong seed, int tileX, int tileY)
    {
        int x = DeterministicMath.FloorDiv(tileX, GroveSpan);
        int y = DeterministicMath.FloorDiv(tileY, GroveSpan);
        float tx = (tileX - (x * GroveSpan)) / (float)GroveSpan;
        float ty = (tileY - (y * GroveSpan)) / (float)GroveSpan;
        float top = float.Lerp(Corner(seed, x, y), Corner(seed, x + 1, y), tx);
        float bottom = float.Lerp(Corner(seed, x, y + 1), Corner(seed, x + 1, y + 1), tx);
        return float.Lerp(top, bottom, ty);
    }

    private static float Corner(ulong seed, int x, int y) => SpatialHash.Hash(seed ^ GroveSalt, x, y) % 1024UL / 1024f;

    private static ReadOnlySpan<Share> SharesOf(UnderworldRegion region) => region switch
    {
        UnderworldRegion.GlowcapForest => s_glowcap,
        UnderworldRegion.SunlessShore => s_shore,
        UnderworldRegion.CrystalForest => s_crystal,
        UnderworldRegion.SeaOfFire => s_fire,
        _ => default,
    };

    private readonly record struct Share(MapPropKind Kind, int Chance, bool IsSolid);
}
