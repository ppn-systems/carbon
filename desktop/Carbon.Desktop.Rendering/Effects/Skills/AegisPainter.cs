// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects.Skills;

/// <summary>The aegis: plates closing into a ward.</summary>
internal static class AegisPainter
{
    private const float CloseSeconds = 0.18f;
    private const float HoldSeconds = 0.3f;
    private const float FarRadius = 34f;
    private const float NearRadius = 22f;
    private const int Plates = 6;

    /// <summary>Paints six plates closing around the figure, which then break up.</summary>
    public static void Paint(ref PixelSurface surface, in CastFrame frame)
    {
        ColorRgba middle = new(250, 204, 21);
        Span<ColorRgba> inks = [new ColorRgba(146, 64, 14), middle, surface.IsLow ? middle : new ColorRgba(254, 249, 195)];
        Span<byte> grid = stackalloc byte[PixelShapes.GridBytes];
        Vector2 centre = frame.Origin + new Vector2(0f, -10f);
        float t = Math.Clamp(frame.Seconds / CloseSeconds, 0f, 1f);
        float radius = float.Lerp(FarRadius, NearRadius, t * t);
        float broken = Math.Clamp((frame.Seconds - HoldSeconds) / (frame.Duration - HoldSeconds), 0f, 1f);
        PixelShapes shapes = new(grid, surface.Cell, centre, new Vector2(56f, 56f));
        float block = shapes.Block;
        for (int i = 0; i < Plates; i++)
        {
            float angle = (i * MathF.Tau / Plates) - (MathF.PI * 0.5f);
            Vector2 way = new(MathF.Cos(angle), MathF.Sin(angle));
            Vector2 at = centre + (way * radius);
            if (frame.Seconds <= HoldSeconds)
            {
                // A small shield: a flat top, a point below, a highlight at its upper left.
                shapes.Box(at + new Vector2(0f, -block), block * 6f, block * 4f, 2);
                shapes.Triangle(at + new Vector2(-block * 3f, block), at + new Vector2(block * 3f, block), at + new Vector2(0f, block * 5f), 2);
                shapes.Box(at + new Vector2(-block * 1.5f, -block * 1.5f), block * 2f, block * 2f, 3);
                continue;
            }

            for (int shard = -1; shard <= 1; shard++)
            {
                Vector2 off = new(way.X - (way.Y * shard * 0.7f), way.Y + (way.X * shard * 0.7f));
                Vector2 piece = at + (off * (4f + (14f * broken))) + new Vector2(0f, broken * broken * 8f);
                shapes.Square(piece, block * (shard == 0 ? 3f : 2f), shard == 0 ? (byte)2 : (byte)3);
            }
        }

        shapes.Shade(1);
        shapes.Flush(ref surface, inks, frame.Opacity);
    }
}
