// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Minimap;

/// <summary>The round edge of the minimap: the bezel ring, its ticks and the north badge.</summary>
internal static class MinimapBezelPainter
{
    private const float NorthBadgeInset = 10f;
    private const int Segments = 96;
    private const float TickWidth = 2f;
    private const float TickLength = 6f;

    internal static readonly ColorRgba RingColor = new(27, 34, 48, 255);
    internal static readonly ColorRgba InnerColor = new(190, 156, 98, 160);

    private static readonly ColorRgba s_tick = new(190, 156, 98, 255);
    private static readonly ColorRgba s_innerShadow = new(0, 0, 0, 70);
    private static readonly ColorRgba s_northBadge = new(15, 23, 42, 240);

    /// <summary>Draws the edge over the terrain and the markers.</summary>
    public static void DrawGeometry(GeometryBatch batch, in RectangleF map)
    {
        // A soft inner shadow sinks the map into the ring; the ring goes on before the north badge, which sits on it.
        float radius = map.Width * 0.5f;
        Vector2 centre = map.Center;
        for (int i = 0; i < 3; i++)
        {
            ColorRgba shade = s_innerShadow with { A = (byte)(s_innerShadow.A >> i) };
            batch.DrawCircle(centre, radius - (i + 1.5f), shade, Segments, 1f);
        }

        batch.DrawCircle(centre, radius + (HudColumnLayout.MapBezel * 0.5f), RingColor, Segments, HudColumnLayout.MapBezel);
        batch.DrawCircle(centre, radius - 0.5f, InnerColor, Segments, 1f);
        float outer = radius + HudColumnLayout.MapBezel;
        batch.FillRectangle(new RectangleF(centre.X + outer - TickLength, centre.Y - (TickWidth * 0.5f), TickLength, TickWidth), s_tick);
        batch.FillRectangle(new RectangleF(centre.X - outer, centre.Y - (TickWidth * 0.5f), TickLength, TickWidth), s_tick);
        batch.FillRectangle(new RectangleF(centre.X - (TickWidth * 0.5f), centre.Y + outer - TickLength, TickWidth, TickLength), s_tick);

        Vector2 north = new(centre.X, map.Y + NorthBadgeInset);
        batch.FillCircle(north, 9f, s_northBadge, 14);
        batch.DrawCircle(north, 9f, UiPalette.TextWarm, 14, 1.2f);
    }

    /// <summary>Draws the north letter on the top edge.</summary>
    public static void DrawText(SpriteBatch spriteBatch, BitmapFont font, in RectangleF map)
    {
        RectangleF northBox = new(map.X + (map.Width * 0.5f) - 9f, map.Y + NorthBadgeInset - 9f, 18f, 18f);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("minimap.north"), in northBox, UiPalette.TextWarm, UiPalette.TextOutline, 0.85f);
    }
}
