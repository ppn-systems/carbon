// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Rendering.Camera;
using Carbon.App.Rendering.Common;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Streaming;

namespace Carbon.App.Rendering.Atmospherics.Dread;

/// <summary>
/// Drag marks, claw marks and old bones on the floor of the underworld, rare and in clusters. A pure function of the
/// place: no state, no seed of the world, nothing to aim at. Allocation-free.
/// </summary>
internal static class FloorRelics
{
    /// <summary>The floor is cut into squares this many tiles wide; some hold a cluster.</summary>
    public const int Square = 22;

    // One square in so many holds a cluster.
    private const uint Rarity = 3;
    private const int MostOfACluster = 5;

    private static readonly ColorRgba s_scratch = new(0x05, 0x03, 0x06, 0xB4);
    private static readonly ColorRgba s_scored = new(0xC8, 0xC0, 0xB4, 0x30);
    private static readonly ColorRgba s_bone = new(0xB6, 0xAC, 0x96, 0xFF);
    private static readonly ColorRgba s_under = new(0x08, 0x06, 0x08, 0x90);

    /// <summary>Gets how many marks the cluster of a square has; 0 where there is none.</summary>
    public static int CountIn(int squareX, int squareY)
    {
        uint hash = Hash(squareX, squareY, 0);
        return hash % Rarity == 0 ? 3 + (int)((hash >> 8) % (MostOfACluster - 2)) : 0;
    }

    /// <summary>Draws the clusters in view.</summary>
    public static void Draw(GeometryBatch batch, ChunkWorld2D world, in ViewBounds view)
    {
        float tileSize = world.TileSize;
        float span = Square * tileSize;
        float pixel = WildPixels.Of(batch);
        ViewBounds near = view.Grown(2f * tileSize);
        for (int sy = (int)MathF.Floor(near.MinY / span); sy <= (int)MathF.Floor(near.MaxY / span); sy++)
        {
            for (int sx = (int)MathF.Floor(near.MinX / span); sx <= (int)MathF.Floor(near.MaxX / span); sx++)
            {
                int count = CountIn(sx, sy);
                if (count == 0)
                {
                    continue;
                }

                uint middle = Hash(sx, sy, 1);
                int centreX = (sx * Square) + 4 + (int)(middle % (Square - 8));
                int centreY = (sy * Square) + 4 + (int)((middle >> 8) % (Square - 8));
                for (int i = 0; i < count; i++)
                {
                    uint one = Hash(sx, sy, 2 + i);
                    int tileX = centreX + (int)(one % 7) - 3;
                    int tileY = centreY + (int)((one >> 4) % 5) - 2;
                    Vector2 at = new((tileX + 0.5f) * tileSize, (tileY + 0.5f) * tileSize);
                    if (near.Holds(at) && OpenFloor.Is(world, tileX, tileY))
                    {
                        Mark(batch, WildPixels.Snap(at, pixel), one >> 8, i, pixel);
                    }
                }
            }
        }
    }

    // The first of a cluster is a drag mark, then claws and bones by chance.
    private static void Mark(GeometryBatch batch, Vector2 at, uint chance, int index, float block)
    {
        int way = (chance & 1) == 0 ? 1 : -1;
        uint kind = index == 0 ? 0u : 1u + ((chance >> 1) % 2);
        if (kind == 0)
        {
            // Two furrows that drift, broken once or twice where what was dragged caught.
            int caught = 3 + (int)((chance >> 2) % 6);
            for (int i = 0; i < 12; i++)
            {
                if (i == caught || i == caught + 1)
                {
                    continue;
                }

                int x = way * ((i * 4) - 24);
                int y = i / 3;
                WildPixels.Block(batch, at, x, y - 6, 4, 2, s_scratch, block);
                WildPixels.Block(batch, at, x, y + 4, 4, 2, s_scratch, block);
                WildPixels.Block(batch, at, x, y + 6, 4, 1, s_scored, block);
            }
        }
        else if (kind == 1)
        {
            // Three slashes side by side, the middle one the longest.
            for (int claw = 0; claw < 3; claw++)
            {
                int length = claw == 1 ? 16 : 12;
                for (int i = 0; i < length; i++)
                {
                    int x = way * ((claw * 7) + (i / 2) - 10);
                    WildPixels.Block(batch, at, x, i - (length / 2), 2, 1, s_scratch, block);
                    WildPixels.Block(batch, at, x + 2, i - (length / 2), 1, 1, s_scored, block);
                }
            }
        }
        else
        {
            // A long bone, a rib or two beside it.
            block *= 2f;
            WildPixels.Block(batch, at, -4, 2, 9, 1, s_under, block);
            WildPixels.Block(batch, at, -4, 1, 9, 1, s_bone, block);
            WildPixels.Block(batch, at, -5, 0, 2, 3, s_bone, block);
            WildPixels.Block(batch, at, 4, 0, 2, 3, s_bone, block);
            for (int rib = 0; rib < 3; rib++)
            {
                WildPixels.Block(batch, at, (way * 6) + (rib * way * 2), -3 + rib, 1, 3, s_bone, block);
                WildPixels.Block(batch, at, (way * 6) + (rib * way * 2) + 1, -3 + rib, 1, 1, s_bone, block);
            }
        }
    }

    private static uint Hash(int x, int y, int salt)
    {
        uint hash = unchecked(((uint)x * 0x9E3779B1u) ^ ((uint)y * 0x85EBCA77u) ^ ((uint)salt * 0xC2B2AE3Du));
        hash ^= hash >> 15;
        hash = unchecked(hash * 0x2C1B3C6Du);
        hash ^= hash >> 13;
        return hash;
    }
}
