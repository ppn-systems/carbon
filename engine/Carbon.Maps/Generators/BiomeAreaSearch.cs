// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Biomes;

namespace Carbon.Maps.Generators;

/// <summary>
/// Finds the nearest tile of one of several biomes, for a quest mark (ADR-122 D3): square rings of
/// <see cref="Step"/> tiles spiral out from the origin. Unlike <see cref="BiomeLocator"/> it asks for no interior, so
/// it gives the nearest edge of an area. Safe to run off the frame.
/// </summary>
public static class BiomeAreaSearch
{
    /// <summary>The lattice step of the spiral, in tiles.</summary>
    public const int Step = 16;

    /// <summary>How far the search reaches, in tiles.</summary>
    public const int MaxRadius = 2000;

    /// <summary>Gets the bit of <paramref name="biome"/> in a biome mask.</summary>
    public static uint Bit(BiomeKind biome) => 1u << (int)biome;

    /// <summary>Searches outwards from the origin for the nearest lattice tile whose biome is in <paramref name="biomes"/>.</summary>
    /// <param name="generator">The public terrain generator.</param>
    /// <param name="biomes">The wanted biomes, one <see cref="Bit"/> each.</param>
    /// <param name="originX">Search origin X, in tiles.</param>
    /// <param name="originY">Search origin Y, in tiles.</param>
    /// <param name="cancelled">Asked once per ring; answering <see langword="true"/> stops the search.</param>
    /// <param name="tileX">The tile found.</param>
    /// <param name="tileY">The tile found.</param>
    /// <returns><see langword="true"/> when a tile lies within <see cref="MaxRadius"/> and the search was not stopped.</returns>
    public static bool TryFindNearest(
        ProceduralWorldGenerator generator,
        uint biomes,
        int originX,
        int originY,
        Func<bool> cancelled,
        out int tileX,
        out int tileY)
    {
        ArgumentNullException.ThrowIfNull(generator);
        ArgumentNullException.ThrowIfNull(cancelled);
        long best = ((long)MaxRadius * MaxRadius) + 1;
        tileX = originX;
        tileY = originY;
        bool found = false;
        for (int ring = 0; ring * Step <= MaxRadius; ring++)
        {
            long reach = (long)ring * Step;
            if (reach * reach >= best)
            {
                break;
            }

            if (cancelled())
            {
                return false;
            }

            for (int ky = -ring; ky <= ring; ky++)
            {
                int stride = Math.Abs(ky) == ring ? 1 : Math.Max(1, 2 * ring);
                for (int kx = -ring; kx <= ring; kx += stride)
                {
                    long dx = (long)kx * Step;
                    long dy = (long)ky * Step;
                    long distance = (dx * dx) + (dy * dy);
                    if (distance >= best)
                    {
                        continue;
                    }

                    int x = originX + (int)dx;
                    int y = originY + (int)dy;
                    // The scan skips rivers; a candidate is confirmed against the full terrain.
                    if ((biomes & Bit(generator.SampleClimateBiome(x, y))) != 0 && (biomes & Bit(generator.SampleTile(x, y).Biome)) != 0)
                    {
                        best = distance;
                        tileX = x;
                        tileY = y;
                        found = true;
                    }
                }
            }
        }

        return found;
    }
}
