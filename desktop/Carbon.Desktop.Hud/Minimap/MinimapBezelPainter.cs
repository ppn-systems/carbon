// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Minimap;

/// <summary>The round edge of the minimap: what cuts the square terrain to a circle, the rim and the north badge.</summary>
internal static class MinimapBezelPainter
{
    private const float NorthBadgeInset = 10f;
    private const int MaskSegments = 12;

    private static readonly ColorRgba s_mapBorder = new(148, 163, 184, 235);
    private static readonly ColorRgba s_innerShadow = new(0, 0, 0, 70);
    private static readonly ColorRgba s_maskFill = new(UiPalette.CardFill.R, UiPalette.CardFill.G, UiPalette.CardFill.B, 255);
    private static readonly ColorRgba s_northBadge = new(15, 23, 42, 240);

    /// <summary>Draws the edge over the terrain and the markers.</summary>
    public static void DrawGeometry(GeometryBatch batch, in RectangleF map)
    {
        // The map is round: the frame's card colour covers the square's corners (terrain, markers and all). A soft
        // inner shadow sinks it into the frame; the border goes on before the north pill so the frame stroke does not
        // cut across the "N"/"B" badge, which sits inside the map rather than on the frame.
        float radius = map.Width * 0.5f;
        DrawRoundMask(batch, in map, s_maskFill);
        for (int i = 0; i < 3; i++)
        {
            ColorRgba shade = s_innerShadow with { A = (byte)(s_innerShadow.A >> i) };
            batch.DrawCircle(map.Center, radius - (i + 1f), shade, MaskSegments * 4, 1f);
        }

        batch.DrawCircle(map.Center, radius, s_mapBorder, MaskSegments * 4, 1.2f);
        Vector2 north = new(map.X + (map.Width * 0.5f), map.Y + NorthBadgeInset);
        batch.FillCircle(north, 9f, s_northBadge, 14);
        batch.DrawCircle(north, 9f, UiPalette.TextWarm, 14, 1.2f);
    }

    /// <summary>Draws the north letter on the top edge.</summary>
    public static void DrawText(SpriteBatch spriteBatch, BitmapFont font, in RectangleF map)
    {
        RectangleF northBox = new(map.X + (map.Width * 0.5f) - 9f, map.Y + NorthBadgeInset - 9f, 18f, 18f);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("minimap.north"), in northBox, UiPalette.TextWarm, UiPalette.TextOutline, 0.85f);
    }

    /// <summary>
    /// Fills the four corners between the square map and its inscribed circle with <paramref name="fill"/>: a fan of
    /// triangles from each corner to its quarter of the circle.
    /// </summary>
    internal static void DrawRoundMask(GeometryBatch batch, in RectangleF map, ColorRgba fill)
    {
        float r = map.Width * 0.5f;
        Vector2 c = map.Center;
        for (int q = 0; q < 4; q++)
        {
            float sx = (q & 1) == 0 ? 1f : -1f;
            float sy = q < 2 ? 1f : -1f;
            Vector2 corner = c + new Vector2(sx * r, sy * r);
            Vector2 prev = c + new Vector2(sx * r, 0f);
            for (int i = 1; i <= MaskSegments; i++)
            {
                float a = i * (MathF.PI * 0.5f / MaskSegments);
                Vector2 next = c + new Vector2(sx * MathF.Cos(a) * r, sy * MathF.Sin(a) * r);
                batch.FillTriangle(corner, prev, next, fill);
                prev = next;
            }
        }
    }
}
