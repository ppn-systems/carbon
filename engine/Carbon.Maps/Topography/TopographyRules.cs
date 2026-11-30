// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Biomes;
using Carbon.Primitives.Hashing;

namespace Carbon.Maps.Topography;

/// <summary>
/// Domain helper mapping procedural noise elevation and biomes to discrete 2.5D topographical height levels
/// and procedural mountain passes / ramp inclines.
/// </summary>
public static class TopographyRules
{
    /// <summary>
    /// Resolves the discrete height level (0: Lowland, 1: Plateau, 2: Mountain) of a tile.
    /// </summary>
    /// <param name="elevation">Continuous elevation noise value [0..1].</param>
    /// <param name="biome">The resolved biome classification.</param>
    /// <returns>A quantized height level between 0 and 2.</returns>
    public static byte ResolveHeightLevel(float elevation, BiomeType biome)
    {
        if (biome is BiomeType.DeepOcean or BiomeType.ShallowWater or BiomeType.BeachSand)
        {
            return 0;
        }

        if (biome is BiomeType.AlpinePeaks || elevation >= 0.70f)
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

    /// <summary>
    /// Checks whether a tile coordinate falls on a designated procedural ramp corridor,
    /// used to prevent foliage and boulder obstructions on mountain highway passes.
    /// Spaced organically every ~6 tiles along straight cliff walls.
    /// </summary>
    public static bool IsPotentialRampSlot(int worldTileX, int worldTileY) => IsRampColumn(worldTileX, worldTileY) || IsRampRow(worldTileX, worldTileY);

    /// <summary>
    /// Evaluates whether a cliff tile naturally forms a walkable mountain pass / ramp incline
    /// connecting two topographical height levels in the procedural infinite world.
    /// Spaced regularly along straight cliff walls; strictly excludes corners to preserve natural geology.
    /// </summary>
    public static RampDirection ResolveProceduralRamp(
        int worldTileX,
        int worldTileY,
        byte currentHeight,
        Func<int, int, byte> heightQuery,
        Func<int, int, bool> isWaterQuery,
        bool isRiverside = false)
    {
        ArgumentNullException.ThrowIfNull(heightQuery);
        ArgumentNullException.ThrowIfNull(isWaterQuery);

        if (currentHeight == 0)
        {
            return RampDirection.None;
        }

        // Only allow ramps on clean straight cliff walls where flanking tiles keep the same wall face
        // (excluding corner zigzags and diagonal chamfers from clipping across steps).
        bool rampColumn = isRiverside || IsRampColumn(worldTileX, worldTileY);
        bool rampRow = isRiverside || IsRampRow(worldTileX, worldTileY);

        if (rampColumn)
        {
            if (IsCleanStraightCliff(worldTileX, worldTileY, currentHeight, dx: 0, dy: 1, heightQuery, isWaterQuery))
            {
                return RampDirection.South;
            }

            if (IsCleanStraightCliff(worldTileX, worldTileY, currentHeight, dx: 0, dy: -1, heightQuery, isWaterQuery))
            {
                return RampDirection.North;
            }
        }

        if (rampRow)
        {
            if (IsCleanStraightCliff(worldTileX, worldTileY, currentHeight, dx: 1, dy: 0, heightQuery, isWaterQuery))
            {
                return RampDirection.East;
            }

            if (IsCleanStraightCliff(worldTileX, worldTileY, currentHeight, dx: -1, dy: 0, heightQuery, isWaterQuery))
            {
                return RampDirection.West;
            }
        }

        return RampDirection.None;
    }

    private static bool IsCleanStraightCliff(
        int x,
        int y,
        byte currentHeight,
        int dx,
        int dy,
        Func<int, int, byte> heightQuery,
        Func<int, int, bool> isWaterQuery)
    {
        if (isWaterQuery(x, y) || isWaterQuery(x + dx, y + dy))
        {
            return false;
        }

        // Front step must drop exactly 1 height level; backing must stay on the plateau.
        if (heightQuery(x + dx, y + dy) != currentHeight - 1 || heightQuery(x - dx, y - dy) < currentHeight)
        {
            return false;
        }

        // Perpendicular axis along the cliff face: both immediate flanks and their step fronts must continue
        // straight without turning into diagonal chamfer corners.
        int px = dy;
        int py = -dx;
        if (heightQuery(x - px, y - py) < currentHeight || heightQuery(x + px, y + py) < currentHeight)
        {
            return false;
        }

        if (heightQuery(x - px + dx, y - py + dy) != currentHeight - 1 ||
            heightQuery(x + px + dx, y + py + dy) != currentHeight - 1)
        {
            return false;
        }

        // Chamfered south corners extend -H upward into the tile above; guard West/East ramps so the southern
        // flank does not turn into a chamfered corner cutting across the stairs.
        return dx == 0 || heightQuery(x, y + 2) >= heightQuery(x, y + 1);
    }

    // Ramps are 2-3 tiles wide and appear once per 6-tile block along straight cliff runs. Outer edge slots
    // (0 and 5) stay unslotted so neighboring blocks never fuse into overly wide staircases.
    private const int RampBlock = 6;
    private const int RampSlotWidth = 3;

    private static bool IsRampColumn(int worldTileX, int worldTileY) =>
        IsJitteredRampBand(worldTileX, worldTileY, 0x0C01UL);

    private static bool IsRampRow(int worldTileX, int worldTileY) =>
        IsJitteredRampBand(worldTileY, worldTileX, 0x0D02UL);

    private static bool IsJitteredRampBand(int primaryCoord, int crossCoord, ulong salt)
    {
        int block = FloorDiv(primaryCoord, RampBlock);
        int offset = 1 + (int)(SpatialHash.Hash32(0x52A3UL, block, FloorDiv(crossCoord, RampBlock * 3), salt) % (RampBlock - RampSlotWidth - 1));
        int slot = primaryCoord - (block * RampBlock);
        return slot >= offset && slot < offset + RampSlotWidth;
    }

    private static int FloorDiv(int a, int b) => a >= 0 ? a / b : ((a + 1) / b) - 1;
}
