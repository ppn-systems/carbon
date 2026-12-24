// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities;

namespace Carbon.Desktop.Rendering.Effects;

/// <summary>
/// Fits a sheet effect to the art-pixel grid (ADR-051): one sheet pixel covers a whole number of art pixels, the sheet stands on a whole
/// pixel and turns in quarter turns, and large sheets are halved once when they load so their pixels are not finer than the world's.
/// </summary>
internal static class VfxPixelSnap
{
    /// <summary>Frames at least this wide or tall are halved.</summary>
    public const int HalvedFrom = 96;

    /// <summary>Gets whether the clip is the shield, sword or clock sign shown above a head.</summary>
    public static bool IsBadge(VfxClipId clipId) =>
        clipId is VfxClipId.SpellDefenseLarge or VfxClipId.SpellAttackLarge or VfxClipId.SpellHasteLarge;

    /// <summary>Gets how many times a sheet with frames of this size is halved; a badge is halved twice.</summary>
    public static int Halvings(VfxClipId clipId, int frameWidth, int frameHeight)
    {
        if (IsBadge(clipId))
        {
            return 2;
        }

        return Math.Max(frameWidth, frameHeight) >= HalvedFrom ? 1 : 0;
    }

    /// <summary>Gets the draw scale: the whole number of art pixels per sheet pixel nearest <paramref name="worldPerSheetPixel"/>, at least one.</summary>
    public static float SheetScale(float worldPerSheetPixel, float artPixel) =>
        MathF.Max(1f, MathF.Round(worldPerSheetPixel / artPixel, MidpointRounding.AwayFromZero)) * artPixel;

    /// <summary>Gets the position moved to the nearest art pixel.</summary>
    public static Vector2 Position(Vector2 position, float artPixel) => new(
        MathF.Round(position.X / artPixel) * artPixel,
        MathF.Round(position.Y / artPixel) * artPixel);

    /// <summary>Gets the angle moved to the nearest quarter turn, the only turns that keep square pixels square.</summary>
    public static float Rotation(float radians) => MathF.Round(radians / (MathF.PI / 2f)) * (MathF.PI / 2f);

    /// <summary>
    /// Halves an RGBA picture: each pixel takes the most frequent colour of its 2x2 block, and between equally frequent ones the most
    /// opaque, so thin lines of a sheet survive. An odd edge counts as transparent.
    /// </summary>
    /// <param name="source">The picture's rows of RGBA bytes.</param>
    /// <param name="stride">Pixels per row of <paramref name="source"/>.</param>
    /// <param name="x">Left edge of the frame to halve.</param>
    /// <param name="y">Top edge of the frame to halve.</param>
    /// <param name="width">Frame width.</param>
    /// <param name="height">Frame height.</param>
    /// <param name="target">Where the halved frame goes.</param>
    /// <param name="targetStride">Pixels per row of <paramref name="target"/>.</param>
    /// <param name="targetX">Left edge in the target.</param>
    /// <param name="targetY">Top edge in the target.</param>
    public static void Halve(
        ReadOnlySpan<byte> source,
        int stride,
        int x,
        int y,
        int width,
        int height,
        Span<byte> target,
        int targetStride,
        int targetX,
        int targetY)
    {
        Span<uint> block = stackalloc uint[4];
        for (int row = 0; row < (height + 1) / 2; row++)
        {
            for (int column = 0; column < (width + 1) / 2; column++)
            {
                for (int i = 0; i < 4; i++)
                {
                    int dx = (column * 2) + (i & 1);
                    int dy = (row * 2) + (i >> 1);
                    block[i] = dx < width && dy < height
                        ? BitConverter.ToUInt32(source.Slice((((y + dy) * stride) + x + dx) * 4, 4))
                        : 0u;
                }

                int at = (((targetY + row) * targetStride) + targetX + column) * 4;
                _ = BitConverter.TryWriteBytes(target.Slice(at, 4), Dominant(block));
            }
        }
    }

    private static uint Dominant(ReadOnlySpan<uint> block)
    {
        uint best = block[0];
        int bestRank = -1;
        for (int i = 0; i < block.Length; i++)
        {
            int count = 0;
            for (int k = 0; k < block.Length; k++)
            {
                count += block[k] == block[i] ? 1 : 0;
            }

            // Alpha is the top byte of a little-endian RGBA word.
            int rank = (count << 8) | (int)(block[i] >> 24);
            if (rank > bestRank)
            {
                best = block[i];
                bestRank = rank;
            }
        }

        return best;
    }
}
