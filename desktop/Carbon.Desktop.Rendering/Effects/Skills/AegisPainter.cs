// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Effects.Sheets;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects.Skills;

/// <summary>The aegis: plates closing into a ward.</summary>
internal static class AegisPainter
{
    private const float CloseSeconds = 0.18f;
    private const float HoldSeconds = 0.3f;
    private const float FarRadius = 30f;
    private const float NearRadius = 18f;

    // The ring lies around the waist: seen from above, it is flatter than it is wide.
    private const float Squash = 0.6f;
    private const int Plates = 6;

    /// <summary>The colour of the motes that gather before this skill, and of each shield's lit edge.</summary>
    public static readonly ColorRgba Mote = new(254, 249, 195);

    /// <summary>The dark line round each shield.</summary>
    public static readonly ColorRgba Outline = new(31, 19, 8);

    /// <summary>
    /// Paints six small shields closing around the figure, which then break up. The far half of the ring is painted with
    /// <paramref name="behind"/>, before the figure is drawn.
    /// </summary>
    public static void Paint(ref PixelSurface surface, in CastFrame frame, bool behind = false)
    {
        ColorRgba middle = new(250, 204, 21);
        ColorRgba lit = surface.IsLow ? middle : Mote;
        ColorRgba shaded = new(146, 64, 14);
        Vector2 centre = frame.Origin + new Vector2(0f, -10f);
        float t = Math.Clamp(frame.Seconds / CloseSeconds, 0f, 1f);
        float radius = float.Lerp(FarRadius, NearRadius, t * t);
        float broken = Math.Clamp((frame.Seconds - HoldSeconds) / (frame.Duration - HoldSeconds), 0f, 1f);
        Span<byte> grid = stackalloc byte[PixelShapes.GridBytes];
        PixelShapes shards = new(grid, surface.Cell, centre, new Vector2(56f, 46f));
        for (int i = 0; i < Plates; i++)
        {
            float angle = i * MathF.Tau / Plates;
            Vector2 way = new(MathF.Cos(angle), MathF.Sin(angle));
            if ((way.Y < -0.01f) != behind)
            {
                continue;
            }

            Vector2 at = centre + new Vector2(way.X * radius, way.Y * radius * Squash);
            if (frame.Seconds <= HoldSeconds)
            {
                Shield(ref surface, at, frame.Opacity, lit, middle, shaded);
                continue;
            }

            for (int shard = -1; shard <= 1; shard++)
            {
                Vector2 off = new(way.X - (way.Y * shard * 0.7f), way.Y + (way.X * shard * 0.7f));
                Vector2 piece = at + (off * (4f + (14f * broken))) + new Vector2(0f, broken * broken * 8f);
                shards.Square(piece, shards.Block * (shard == 0 ? 2f : 1f), shard == 0 ? (byte)2 : (byte)3);
            }
        }

        shards.Shade(1);
        Span<ColorRgba> inks = [shaded, middle, lit];
        shards.Flush(ref surface, inks, frame.Opacity);
    }

    // Five cells square with a one-cell outline: lit down the left edge, shaded down the right, pointed below.
    private static void Shield(ref PixelSurface surface, Vector2 at, float opacity, ColorRgba lit, ColorRgba body, ColorRgba shaded)
    {
        int x = (int)MathF.Round((at.X / surface.Cell) - 2.5f);
        int y = (int)MathF.Round((at.Y / surface.Cell) - 2.5f);
        byte alpha = (byte)(255f * opacity);
        ColorRgba edge = Outline.WithAlpha(alpha);
        surface.Fill(x, y - 1, 5, 1, edge);
        surface.Fill(x - 1, y, 1, 3, edge);
        surface.Fill(x + 5, y, 1, 3, edge);
        surface.Fill(x, y + 3, 1, 1, edge);
        surface.Fill(x + 4, y + 3, 1, 1, edge);
        surface.Fill(x + 1, y + 4, 1, 1, edge);
        surface.Fill(x + 3, y + 4, 1, 1, edge);
        surface.Fill(x + 2, y + 5, 1, 1, edge);
        surface.Fill(x, y, 1, 3, lit.WithAlpha(alpha));
        surface.Fill(x + 1, y + 3, 1, 1, lit.WithAlpha(alpha));
        surface.Fill(x + 1, y, 3, 3, body.WithAlpha(alpha));
        surface.Fill(x + 2, y + 3, 1, 1, body.WithAlpha(alpha));
        surface.Fill(x + 4, y, 1, 3, shaded.WithAlpha(alpha));
        surface.Fill(x + 3, y + 3, 1, 1, shaded.WithAlpha(alpha));
        surface.Fill(x + 2, y + 4, 1, 1, shaded.WithAlpha(alpha));
    }
}
