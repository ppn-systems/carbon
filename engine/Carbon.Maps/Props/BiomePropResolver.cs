// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Biomes;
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

    /// <summary>Gets whether a world tile lies in the endgame band where starfall ore can appear (ADR-053).</summary>
    /// <param name="worldTileX">World tile X.</param>
    /// <param name="worldTileY">World tile Y.</param>
    /// <returns><see langword="true"/> at <see cref="StarfallBandTiles"/> tiles or more from the origin.</returns>
    public static bool IsStarfallBand(int worldTileX, int worldTileY) =>
        ((long)worldTileX * worldTileX) + ((long)worldTileY * worldTileY) >= (long)StarfallBandTiles * StarfallBandTiles;

    /// <summary>
    /// Evaluates whether a prop spawns at the given world tile coordinate and resolves its attributes.
    /// Incorporates macro foliage density (producing vast open meadows vs dense ancient copses)
    /// and continuous geological mineral veins (producing clean exploration land punctuated by clustered mining veins).
    /// </summary>
    /// <param name="worldTileX">Tile X coordinate in world space.</param>
    /// <param name="worldTileY">Tile Y coordinate in world space.</param>
    /// <param name="localX">Local X coordinate within the chunk [0..31].</param>
    /// <param name="localY">Local Y coordinate within the chunk [0..31].</param>
    /// <param name="biome">Biome classification of the underlying terrain.</param>
    /// <param name="elevation">Continuous terrain elevation [0..1].</param>
    /// <param name="foliageDensity">Continuous macro foliage density noise [0..1].</param>
    /// <param name="mineralNoise">Continuous geological mineral vein noise [0..1].</param>
    /// <param name="isNearWater">Whether the tile is water or immediately adjacent to a river/ocean shore.</param>
    /// <param name="tileSize">Physical dimension of a tile in world units.</param>
    /// <param name="seed">Deterministic generation seed.</param>
    /// <param name="prop">The populated prop if successfully placed.</param>
    /// <returns>True if a prop is present on this tile; otherwise false.</returns>
    internal static bool TryResolveProp(
        int worldTileX,
        int worldTileY,
        int localX,
        int localY,
        BiomeKind biome,
        float elevation,
        float foliageDensity,
        float mineralNoise,
        bool isNearWater,
        float tileSize,
        ulong seed,
        out MapProp prop) =>
        TryResolveProp(
            worldTileX,
            worldTileY,
            localX,
            localY,
            biome,
            elevation,
            foliageDensity,
            mineralNoise,
            isNearWater,
            tileSize,
            seed,
            keepClear: false,
            zoneTier: 1,
            out prop);

    /// <summary>
    /// Evaluates whether a prop spawns at the given world tile coordinate, honoring road/cliff clearance
    /// and zone-tier mineral density scaling.
    /// </summary>
    /// <param name="worldTileX">Tile X coordinate in world space.</param>
    /// <param name="worldTileY">Tile Y coordinate in world space.</param>
    /// <param name="localX">Local X coordinate within the chunk [0..31].</param>
    /// <param name="localY">Local Y coordinate within the chunk [0..31].</param>
    /// <param name="biome">Biome classification of the underlying terrain.</param>
    /// <param name="elevation">Continuous terrain elevation [0..1].</param>
    /// <param name="foliageDensity">Continuous macro foliage density noise [0..1].</param>
    /// <param name="mineralNoise">Continuous geological mineral vein noise [0..1].</param>
    /// <param name="isNearWater">Whether the tile is water or immediately adjacent to a river/ocean shore.</param>
    /// <param name="tileSize">Physical dimension of a tile in world units.</param>
    /// <param name="seed">Deterministic generation seed.</param>
    /// <param name="keepClear">True when adjacent to a road, bridge, or cliff edge and props must stay clear.</param>
    /// <param name="zoneTier">MMORPG zone danger tier (1..3) scaling ore richness.</param>
    /// <param name="prop">The populated prop if successfully placed.</param>
    /// <returns>True if a prop is present on this tile; otherwise false.</returns>
    public static bool TryResolveProp(
        int worldTileX,
        int worldTileY,
        int localX,
        int localY,
        BiomeKind biome,
        float elevation,
        float foliageDensity,
        float mineralNoise,
        bool isNearWater,
        float tileSize,
        ulong seed,
        bool keepClear,
        byte zoneTier,
        out MapProp prop)
    {
        prop = default;
        if (keepClear)
        {
            return false;
        }

        // Aquatic biomes do not spawn standard land props
        if (biome is BiomeKind.DeepOcean or BiomeKind.ShallowWater)
        {
            return false;
        }

        // Fast deterministic spatial hash per tile
        ulong tileSeed = SpatialHash.Hash(seed, worldTileX, worldTileY);
        DeterministicRandom rng = new(tileSeed);

        float roll = rng.NextFloat(0f, 1f);
        float offsetX = rng.NextFloat(tileSize * 0.3f, tileSize * 0.7f);
        float offsetY = rng.NextFloat(tileSize * 0.3f, tileSize * 0.7f);
        float worldX = (worldTileX * tileSize) + offsetX;
        float worldY = (worldTileY * tileSize) + offsetY;
        float scaleVar = rng.NextFloat(0.92f, 1.18f);

        BiomePropTable table = BiomePropTables.Get(biome);

        // 1. Mineral veins: sparse mineral pockets (~98-99% of land has no ore); veins concentrate in highlands and higher danger tiers.
        float veinThreshold = table.VeinThreshold;
        if (elevation >= 0.70f)
        {
            veinThreshold -= 0.02f;
        }
        else if (elevation >= 0.54f)
        {
            veinThreshold -= 0.01f;
        }

        if (zoneTier >= 3)
        {
            veinThreshold -= 0.03f;
        }
        else if (zoneTier == 2)
        {
            veinThreshold -= 0.01f;
        }

        // Anti-clump checkerboard keeps mineral outcrops spaced at >= 2 tiles and sparse inside each vein.
        bool isOreSlot = ((worldTileX & 1) == 0) && ((worldTileY & 1) == 0);
        bool isVeinNode = !isNearWater && isOreSlot && mineralNoise >= veinThreshold &&
            (SpatialHash.Hash32(seed, worldTileX, worldTileY, 0x5E1AUL) % 9) == 0;

        // 2. Rare ancient shrines in secluded high-density groves (~1 in 200 tiles).
        if (!isNearWater && mineralNoise >= 0.86f && foliageDensity >= 0.76f &&
            (SpatialHash.Hash32(seed, worldTileX, worldTileY, 0x5A41UL) % 67) == 0)
        {
            prop = MapProp.Create(MapPropKind.AncientShrine, localX, localY, worldX, worldY, radius: 34f * scaleVar, isSolid: true, 0x818CF8FF, 0x4338CAFF, 1.3f);
            return true;
        }

        if (isVeinNode)
        {
            // Starfall ore (ADR-053): a rare fallen-star rock on any land vein node of the endgame band.
            if (IsStarfallBand(worldTileX, worldTileY) &&
                (SpatialHash.Hash32(seed, worldTileX, worldTileY, 0x57A2UL) % StarfallOneIn) == 0)
            {
                prop = MapProp.Create(MapPropKind.StarfallVein, localX, localY, worldX, worldY, radius: 21f * scaleVar, isSolid: true, 0x2E1065FF, 0xC4B5FDFF, scaleVar);
                return true;
            }

            int ore = BiomePropTable.Pick(table.Ores, roll, foliageDensity);
            if (ore >= 0)
            {
                prop = Create(table.Ores[ore], localX, localY, worldX, worldY, scaleVar);
                return true;
            }

            if (table.VeinExclusive)
            {
                return false;
            }
        }

        // Occasional non-vein field boulders & rock outcrops on plains, woods, and highlands (spaced on 2x2 ore slots).
        if (!isNearWater && isOreSlot && mineralNoise >= 0.68f &&
            (SpatialHash.Hash32(seed, worldTileX, worldTileY, 0xB01DUL) % 79) == 0)
        {
            prop = MapProp.Create(MapPropKind.Boulder, localX, localY, worldX, worldY, radius: 21f * scaleVar, isSolid: true, 0x7A7E84FF, 0x9CA0A6FF, scaleVar);
            return true;
        }

        // 3. Staggered hexagonal lattice for trees (x + 2y ≡ 0 mod 5): at least sqrt(5) ~= 2.24 tiles between trunks,
        // keeping tree crowns distinct and exploration lanes open.
        int lattice = (worldTileX + (worldTileY * 2)) % 5;
        if (lattice < 0)
        {
            lattice += 5;
        }

        bool isTreeSlot = !isNearWater && lattice == 0;

        // 4. Vegetation layers, first matching condition wins.
        PropLayer[] layers = table.Layers;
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
                prop = Create(layer.Rules[pick], localX, localY, worldX, worldY, scaleVar);
                return true;
            }

            if (layer.Exclusive)
            {
                return false;
            }
        }

        return false;
    }

    private static MapProp Create(in PropRule rule, int localX, int localY, float worldX, float worldY, float scale) =>
        MapProp.Create(rule.Type, localX, localY, worldX, worldY, radius: rule.Radius * scale, rule.IsSolid, rule.Primary, rule.Secondary, scale);
}
