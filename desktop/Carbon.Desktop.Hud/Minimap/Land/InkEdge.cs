// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Data;

namespace Carbon.Desktop.Hud.Minimap.Land;

/// <summary>
/// How the paint ends: the eaten tiles are left clear, the last tile of land is a line of ink, and on the two tiles behind
/// it the land is washed out toward the paper, unevenly.
/// </summary>
internal static class InkEdge
{
    /// <summary>Tiles around the chunk that the fog mask has to know.</summary>
    public const int Reach = 3;

    /// <summary>The side of the fog mask.</summary>
    public const int Padded = Chunk2D.Size + (2 * Reach);

    private const float NearWash = 0.35f;
    private const float FarWash = 0.15f;
    private const int WashSalt = 83;

    /// <summary>Paints the edge onto <paramref name="picture"/> of the chunk the mask belongs to.</summary>
    /// <param name="fog">Which tiles are eaten, <see cref="Padded"/> square, the chunk in its middle.</param>
    /// <param name="chunkX">Chunk column, which places the unevenness of the wash.</param>
    /// <param name="chunkY">Chunk row.</param>
    /// <param name="picture">The picture, RGBA.</param>
    public static void Paint(ReadOnlySpan<bool> fog, int chunkX, int chunkY, Span<byte> picture)
    {
        // Steps from the nearest eaten tile: 0 eaten, 1 the ink, 2 and 3 the wash.
        Span<byte> steps = stackalloc byte[Padded * Padded];
        for (int i = 0; i < steps.Length; i++)
        {
            steps[i] = fog[i] ? (byte)0 : byte.MaxValue;
        }

        for (byte step = 1; step <= Reach; step++)
        {
            for (int y = 1; y < Padded - 1; y++)
            {
                for (int x = 1; x < Padded - 1; x++)
                {
                    int i = (y * Padded) + x;
                    if (steps[i] == byte.MaxValue &&
                        (steps[i - 1] == step - 1 || steps[i + 1] == step - 1 || steps[i - Padded] == step - 1 || steps[i + Padded] == step - 1))
                    {
                        steps[i] = step;
                    }
                }
            }
        }

        for (int ly = 0; ly < Chunk2D.Size; ly++)
        {
            for (int lx = 0; lx < Chunk2D.Size; lx++)
            {
                Span<byte> pixel = picture.Slice(((ly * Chunk2D.Size) + lx) * 4, 4);
                switch (steps[((ly + Reach) * Padded) + lx + Reach])
                {
                    case 0:
                        pixel.Clear();
                        break;
                    case 1:
                        Set(pixel, MapColors.Ink);
                        break;
                    case byte step when step <= Reach:
                        Wash(pixel, step, TileHash.At((chunkX * Chunk2D.Size) + lx, (chunkY * Chunk2D.Size) + ly, WashSalt));
                        break;
                    default:
                        break;
                }
            }
        }
    }

    // The nearer tile is mostly washed the stronger, the farther one the weaker or not at all.
    private static void Wash(Span<byte> pixel, int step, uint chance)
    {
        float amount = step == 2 ? (chance % 4 == 0 ? FarWash : NearWash) : (chance % 2 == 0 ? FarWash : 0f);
        ColorRgba paper = MapColors.Paper;
        pixel[0] = (byte)(pixel[0] + ((paper.R - pixel[0]) * amount));
        pixel[1] = (byte)(pixel[1] + ((paper.G - pixel[1]) * amount));
        pixel[2] = (byte)(pixel[2] + ((paper.B - pixel[2]) * amount));
    }

    private static void Set(Span<byte> pixel, ColorRgba color)
    {
        pixel[0] = color.R;
        pixel[1] = color.G;
        pixel[2] = color.B;
        pixel[3] = color.A;
    }
}
