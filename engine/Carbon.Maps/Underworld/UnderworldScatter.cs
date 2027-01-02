// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Caverns;
using Carbon.Maps.Data;
using Carbon.Primitives.Hashing;

namespace Carbon.Maps.Underworld;

/// <summary>
/// What stands on a tile of the underworld: mostly stone, and plants only here and there but in the Glowcap Forest
/// (ADR-227 D6). A function of the seed, the tile and its ground. Reading it allocates nothing.
/// </summary>
internal static class UnderworldScatter
{
    private const ulong Salt = 0x7B3E9D51C6A2F048UL;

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
        new(MapPropKind.CrystalFan, 35, true),
        new(MapPropKind.GeodeBoulder, 30, true),
        new(MapPropKind.SingingShards, 20, false),
        new(MapPropKind.StalagmiteSpire, 70, true),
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
    /// <returns><see langword="false"/> for a bare tile; rock, water and lava are always bare.</returns>
    public static bool TryPlace(
        ulong seed, int tileX, int tileY, in UnderworldTile tile, float tileSize, out MapProp prop)
    {
        prop = default;
        if (tile.Soil is not (UnderworldSoil.Floor or UnderworldSoil.Way))
        {
            return false;
        }

        ulong hash = SpatialHash.Hash(seed ^ Salt, tileX, tileY);
        int roll = (int)(hash % 10000UL);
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

            float scale = 0.85f + ((hash >> 20) % 31UL * 0.01f);
            Vector2 at = new(
                TileSpace.Middle(tileX, tileSize) + ((int)((hash >> 32) % 9UL) - 4),
                TileSpace.Middle(tileY, tileSize) + ((int)((hash >> 44) % 9UL) - 4));
            prop = CavernPropLook.Of(share.Kind).Put(tileX, tileY, share.Kind, at.X, at.Y, scale, share.IsSolid).Prop;
            return true;
        }

        return false;
    }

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
