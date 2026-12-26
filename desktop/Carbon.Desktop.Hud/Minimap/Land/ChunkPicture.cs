// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Data;

namespace Carbon.Desktop.Hud.Minimap.Land;

/// <summary>
/// Turns a chunk's baked ground into the picture both maps upload: the painted edge of the unexplored and the small signs
/// of the land. Pure: the same ground gives the same picture.
/// </summary>
internal static class ChunkPicture
{
    /// <summary>Bytes of one picture.</summary>
    public const int PixelByteCount = Chunk2D.Size * Chunk2D.Size * 4;

    public static void Compose(in ChunkGround ground, Span<byte> picture)
    {
        ground.Pixels.CopyTo(picture);
        Span<bool> fog = stackalloc bool[InkEdge.Padded * InkEdge.Padded];
        if (ground.Explored != ExploredNeighbours.All)
        {
            MarkFog(in ground, fog);
            InkEdge.Paint(fog, ground.ChunkX, ground.ChunkY, picture);
        }

        LandSigns.Stamp(in ground, fog, picture);
    }

    private static void MarkFog(in ChunkGround ground, Span<bool> fog)
    {
        for (int y = 0; y < InkEdge.Padded; y++)
        {
            for (int x = 0; x < InkEdge.Padded; x++)
            {
                fog[(y * InkEdge.Padded) + x] = FogEdge.IsUnder(
                    x - InkEdge.Reach, y - InkEdge.Reach, ground.ChunkX, ground.ChunkY, ground.Explored, ground.Places);
            }
        }
    }
}
