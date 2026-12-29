// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;

namespace Carbon.Maps.Landmarks.Places;

/// <summary>
/// The water of a hot spring's pool (ADR-213 D2): a union of ellipses over the pool's footprint, in units of a 32-unit
/// tile, so that the server, the client and the art agree on who stands in it. It is no water of the terrain.
/// </summary>
public static class SpringPool
{
    /// <summary>Width of the pool's piece in tiles.</summary>
    public const int Width = 7;

    /// <summary>Height of the pool's piece in tiles.</summary>
    public const int Height = 5;

    private const float UnitsPerTile = 32f;

    // Centre and radii; the art draws the rim about the same outline.
    private static readonly (float X, float Y, float Rx, float Ry)[] s_water =
    [
        (96f, 76f, 72f, 52f),
        (144f, 90f, 58f, 46f),
        (70f, 96f, 46f, 34f),
    ];

    /// <summary>Gets whether a point of the footprint, in units from its top-left corner, is in the water.</summary>
    public static bool Covers(float x, float y)
    {
        foreach ((float centreX, float centreY, float rx, float ry) in s_water)
        {
            float dx = (x - centreX) / rx;
            float dy = (y - centreY) / ry;
            if ((dx * dx) + (dy * dy) <= 1f)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Gets whether a foot at <paramref name="foot"/> (world units) stands in the water of a pool. Allocates nothing.</summary>
    public static bool IsBathing(ChunkWorld2D world, Vector2 foot)
    {
        System.ArgumentNullException.ThrowIfNull(world);
        float x = foot.X / world.TileSize;
        float y = foot.Y / world.TileSize;
        int tileX = (int)System.MathF.Floor(x);
        int tileY = (int)System.MathF.Floor(y);
        if (!world.Buildings.TryGetStructure(tileX, tileY, out StructureTile piece) || piece.Type != StructureKind.HotSpring ||
            piece.IsDestroyed || !world.Records.TryGetRecord(tileX, tileY, out StructureRecord record))
        {
            return false;
        }

        return Covers((x - (tileX - record.AnchorOffsetX)) * UnitsPerTile, (y - (tileY - record.AnchorOffsetY)) * UnitsPerTile);
    }
}
