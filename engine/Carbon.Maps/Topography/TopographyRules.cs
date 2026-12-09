// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Biomes;

namespace Carbon.Maps.Topography;

/// <summary>
/// Domain helper mapping procedural noise elevation and biomes to discrete 2.5D topographical height levels.
/// </summary>
public static class TopographyRules
{
    /// <summary>
    /// Resolves the discrete height level (0: Lowland, 1: Plateau, 2: Mountain) of a tile.
    /// </summary>
    /// <param name="elevation">Continuous elevation noise value [0..1].</param>
    /// <param name="biome">The resolved biome classification.</param>
    /// <returns>A quantized height level between 0 and 2.</returns>
    public static byte ResolveHeightLevel(float elevation, BiomeKind biome)
    {
        if (biome is BiomeKind.DeepOcean or BiomeKind.ShallowWater or BiomeKind.BeachSand)
        {
            return 0;
        }

        if (biome is BiomeKind.AlpinePeaks || elevation >= 0.70f)
        {
            return 2;
        }

        if (elevation >= 0.54f)
        {
            return 1;
        }

        return 0;
    }

    /// <summary>Relief from which terrain becomes mountain (height level 2).</summary>
    public const float MountainRelief = 0.75f;

    /// <summary>Relief from which terrain becomes plateau (height level 1).</summary>
    public const float PlateauRelief = 0.56f;

    /// <summary>
    /// Shared 2.5D cliff drop face height in world units used by terrain rendering
    /// (<c>ChunkGeometryBaker</c>) and grounded cliff-lip collision (<c>WorldCollision</c>, <c>AiNavigationSteerer</c>).
    /// </summary>
    public const float CliffFaceHeight = 14f;

    /// <summary>
    /// Resolves the discrete height level from smooth coarse relief and coastal buffer elevation so plateaus,
    /// mountain peaks, and rivers crossing them share continuous height bands free of one-tile pillars or uphill waterfalls.
    /// </summary>
    /// <param name="relief">Smooth relief (low-octave elevation plus ridges).</param>
    /// <param name="elevation">Coastal baseline elevation of the tile.</param>
    /// <returns>0 (lowland), 1 (plateau) or 2 (mountain).</returns>
    public static byte ResolveTerrainHeightLevel(float relief, float elevation)
    {
        // Sea, beaches and coastal lowlands stay at level 0 so coasts never form vertical sea cliffs.
        if (elevation < 0.42f)
        {
            return 0;
        }

        if (relief >= MountainRelief)
        {
            return 2;
        }

        return relief >= PlateauRelief ? (byte)1 : (byte)0;
    }
}
