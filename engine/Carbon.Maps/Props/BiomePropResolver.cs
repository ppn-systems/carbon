// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Primitives.Hashing;
using Carbon.Primitives.Random;

namespace Carbon.Maps.Props;

/// <summary>
/// Resolves and populates procedural trees, mineral ore deposits, foliage, and environmental landmarks
/// specific to each Whittaker biome using continuous macro density fields and cellular clustering.
/// Guarantees zero heap allocation on chunk population hot paths.
/// </summary>
public static class BiomePropResolver
{
    /// <summary>Distance in tiles from the world origin where the endgame band, and starfall ore, begins (ADR-053).</summary>
    public const int StarfallBandTiles = 2500;

    /// <summary>One vein node in this many inside the endgame band becomes a starfall vein (ADR-053).</summary>
    public const uint StarfallOneIn = 24;

    private const float ShrineScale = 1.3f;

    // Placed by rules of their own, not by a biome table, so their roll limit is never read.
    private static readonly PropRule s_shrine = new(MapPropKind.AncientShrine, 1f, 34f, true, 0x818CF8FF, 0x4338CAFF);
    private static readonly PropRule s_starfallVein = new(MapPropKind.StarfallVein, 1f, 21f, true, 0x2E1065FF, 0xC4B5FDFF);
    private static readonly PropRule s_fieldBoulder = new(MapPropKind.Boulder, 1f, 21f, true, 0x7A7E84FF, 0x9CA0A6FF);

    /// <summary>Gets whether a world tile lies in the endgame band where starfall ore can appear (ADR-053).</summary>
    /// <param name="worldTileX">World tile X.</param>
    /// <param name="worldTileY">World tile Y.</param>
    /// <returns><see langword="true"/> at <see cref="StarfallBandTiles"/> tiles or more from the origin.</returns>
    public static bool IsStarfallBand(int worldTileX, int worldTileY) =>
        ((long)worldTileX * worldTileX) + ((long)worldTileY * worldTileY) >= (long)StarfallBandTiles * StarfallBandTiles;

    /// <summary>
    /// Evaluates whether a prop spawns on a tile and resolves its attributes, honoring road and cliff clearance and
    /// zone-tier mineral density scaling. Macro foliage density makes open meadows and dense copses; continuous mineral
    /// veins leave clean exploration land punctuated by clustered mining veins.
    /// </summary>
    /// <param name="tile">The tile.</param>
    /// <param name="ground">What its ground offers.</param>
    /// <param name="tileSize">Physical dimension of a tile in world units.</param>
    /// <param name="seed">Deterministic generation seed.</param>
    /// <param name="prop">The populated prop if successfully placed.</param>
    /// <returns>True if a prop is present on this tile; otherwise false.</returns>
    public static bool TryResolveProp(in PropTile tile, in PropGround ground, float tileSize, ulong seed, out MapProp prop)
    {
        prop = default;
        if (ground.KeepClear || ground.Biome is BiomeKind.DeepOcean or BiomeKind.ShallowWater)
        {
            return false;
        }

        // The first draw of the tile picks the rule; the draws that place it are only spent on a tile that has a prop.
        DeterministicRandom rng = new(SpatialHash.Hash(seed, tile.World.X, tile.World.Y));
        float roll = rng.NextFloat(0f, 1f);
        BiomePropTable table = BiomePropTables.Get(ground.Biome);

        bool found = ground.IsNearWater
            // Shrines, veins, boulders and trees all need dry land.
            ? TryPickVegetation(table.Layers, isTreeSlot: false, isNearWater: true, ground.FoliageDensity, roll, out PropRule rule)
            : TryPickOnDryLand(table, in tile, in ground, seed, roll, out rule);
        if (!found)
        {
            return false;
        }

        prop = Place(in rule, ref rng, in tile, tileSize);
        return true;
    }

    // Shrine, then vein node, then field boulder, then vegetation: the first that takes the tile wins.
    private static bool TryPickOnDryLand(
        BiomePropTable table,
        in PropTile tile,
        in PropGround ground,
        ulong seed,
        float roll,
        out PropRule rule)
    {
        (int worldTileX, int worldTileY) = tile.World;
        float foliageDensity = ground.FoliageDensity;
        float mineralNoise = ground.MineralNoise;

        // Rare ancient shrines in secluded high-density groves (~1 in 200 tiles).
        if (mineralNoise >= 0.86f && foliageDensity >= 0.76f && (SpatialHash.Hash32(seed, worldTileX, worldTileY, 0x5A41UL) % 67) == 0)
        {
            rule = s_shrine;
            return true;
        }

        // Anti-clump checkerboard keeps mineral outcrops spaced at >= 2 tiles and sparse inside each vein.
        bool isOreSlot = ((worldTileX & 1) == 0) && ((worldTileY & 1) == 0);
        if (isOreSlot && mineralNoise >= VeinThreshold(table, ground.Elevation, ground.ZoneTier) &&
            (SpatialHash.Hash32(seed, worldTileX, worldTileY, 0x5E1AUL) % 9) == 0)
        {
            if (TryPickOre(table, worldTileX, worldTileY, foliageDensity, seed, roll, out rule))
            {
                return true;
            }

            if (table.VeinExclusive)
            {
                return false;
            }
        }

        // Occasional non-vein field boulders & rock outcrops on plains, woods, and highlands (spaced on 2x2 ore slots).
        if (isOreSlot && mineralNoise >= 0.68f && (SpatialHash.Hash32(seed, worldTileX, worldTileY, 0xB01DUL) % 79) == 0)
        {
            rule = s_fieldBoulder;
            return true;
        }

        return TryPickVegetation(table.Layers, IsTreeSlot(worldTileX, worldTileY), isNearWater: false, foliageDensity, roll, out rule);
    }

    // Sparse mineral pockets (~98-99% of land has no ore); veins concentrate in highlands and higher danger tiers.
    private static float VeinThreshold(BiomePropTable table, float elevation, byte zoneTier)
    {
        float threshold = table.VeinThreshold;
        if (elevation >= 0.70f)
        {
            threshold -= 0.02f;
        }
        else if (elevation >= 0.54f)
        {
            threshold -= 0.01f;
        }

        if (zoneTier >= 3)
        {
            threshold -= 0.03f;
        }
        else if (zoneTier == 2)
        {
            threshold -= 0.01f;
        }

        return threshold;
    }

    private static bool TryPickOre(
        BiomePropTable table,
        int worldTileX,
        int worldTileY,
        float foliageDensity,
        ulong seed,
        float roll,
        out PropRule rule)
    {
        // Starfall ore (ADR-053): a rare fallen-star rock on any land vein node of the endgame band.
        if (IsStarfallBand(worldTileX, worldTileY) && (SpatialHash.Hash32(seed, worldTileX, worldTileY, 0x57A2UL) % StarfallOneIn) == 0)
        {
            rule = s_starfallVein;
            return true;
        }

        int ore = BiomePropTable.Pick(table.Ores, roll, foliageDensity);
        rule = ore >= 0 ? table.Ores[ore] : default;
        return ore >= 0;
    }

    // Staggered hexagonal lattice for trees (x + 2y = 0 mod 5): at least sqrt(5) ~= 2.24 tiles between trunks,
    // keeping tree crowns distinct and exploration lanes open. A negative remainder of zero is still zero.
    private static bool IsTreeSlot(int worldTileX, int worldTileY) => (worldTileX + (worldTileY * 2)) % 5 == 0;

    // Vegetation layers, first matching condition wins.
    private static bool TryPickVegetation(
        PropLayer[] layers,
        bool isTreeSlot,
        bool isNearWater,
        float foliageDensity,
        float roll,
        out PropRule rule)
    {
        for (int i = 0; i < layers.Length; i++)
        {
            PropLayer layer = layers[i];
            if ((layer.TreeSlot && !isTreeSlot) || (layer.AwayFromWater && isNearWater) || foliageDensity < layer.MinFoliage)
            {
                continue;
            }

            int pick = BiomePropTable.Pick(layer.Rules, roll, foliageDensity);
            if (pick >= 0)
            {
                rule = layer.Rules[pick];
                return true;
            }

            if (layer.Exclusive)
            {
                break;
            }
        }

        rule = default;
        return false;
    }

    private static MapProp Place(in PropRule rule, ref DeterministicRandom rng, in PropTile tile, float tileSize)
    {
        float offsetX = rng.NextFloat(tileSize * 0.3f, tileSize * 0.7f);
        float offsetY = rng.NextFloat(tileSize * 0.3f, tileSize * 0.7f);
        float worldX = (tile.World.X * tileSize) + offsetX;
        float worldY = (tile.World.Y * tileSize) + offsetY;
        float variation = rng.NextFloat(0.92f, 1.18f);

        // A shrine is drawn at one scale; only its radius varies.
        float scale = rule.Type == MapPropKind.AncientShrine ? ShrineScale : variation;
        PropSite site = new(tile.Local, new Vector2(worldX, worldY));
        PropColors colors = new(Primary: rule.Primary, Secondary: rule.Secondary);
        return MapProp.Create(rule.Type, in site, radius: rule.Radius * variation, rule.IsSolid, colors, scale);
    }
}
