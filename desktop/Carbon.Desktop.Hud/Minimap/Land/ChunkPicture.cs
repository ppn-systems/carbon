// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Data;

namespace Carbon.Desktop.Hud.Minimap.Land;

/// <summary>
/// Turns a chunk's baked ground into the picture both maps upload: the ragged edge of the unexplored and the small signs
/// of the land. Pure: the same ground gives the same picture.
/// </summary>
internal static class ChunkPicture
{
    /// <summary>Bytes of one picture.</summary>
    public const int PixelByteCount = Chunk2D.Size * Chunk2D.Size * 4;

    // The tiles of the chunk and one step around it.
    private const int Padded = Chunk2D.Size + 2;

    public static void Compose(in ChunkGround ground, Span<byte> picture)
    {
        ground.Pixels.CopyTo(picture);
        Span<bool> fog = stackalloc bool[Padded * Padded];
        if (ground.Explored != ExploredNeighbours.All)
        {
            MarkFog(in ground, fog);
            PaintFog(fog, picture);
        }

        LandSigns.Stamp(in ground, fog, picture);
    }

    private static void MarkFog(in ChunkGround ground, Span<bool> fog)
    {
        for (int ly = -1; ly <= Chunk2D.Size; ly++)
        {
            for (int lx = -1; lx <= Chunk2D.Size; lx++)
            {
                fog[((ly + 1) * Padded) + lx + 1] = FogEdge.IsUnder(lx, ly, ground.ChunkX, ground.ChunkY, ground.Explored);
            }
        }
    }

    // What lies under the fog is left clear, so the plate and its clouds show; the land beside it gets the rim.
    private static void PaintFog(ReadOnlySpan<bool> fog, Span<byte> picture)
    {
        for (int ly = 0; ly < Chunk2D.Size; ly++)
        {
            for (int lx = 0; lx < Chunk2D.Size; lx++)
            {
                int cell = ((ly + 1) * Padded) + lx + 1;
                int o = ((ly * Chunk2D.Size) + lx) * 4;
                if (fog[cell])
                {
                    picture.Slice(o, 4).Clear();
                }
                else if (fog[cell - 1] || fog[cell + 1] || fog[cell - Padded] || fog[cell + Padded])
                {
                    ColorRgba rim = MapColors.Rim;
                    picture[o] = rim.R;
                    picture[o + 1] = rim.G;
                    picture[o + 2] = rim.B;
                    picture[o + 3] = rim.A;
                }
            }
        }
    }
}
