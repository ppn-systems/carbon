// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Inventory.Catalog;

/// <summary>The red slot that destroys the carried stack, on every page of the catalog.</summary>
internal static class CatalogDestroySlot
{
    private static readonly ColorRgba s_hoverFill = new(115, 28, 32, 240);
    private static readonly ColorRgba s_crossFill = new(244, 96, 96, 255);

    /// <summary>Gets the colour of its edge at rest, which its tip carries too.</summary>
    public static ColorRgba Edge { get; } = new(210, 76, 76, 230);

    public static bool TryHit(Vector2 mouse, in PlayerModalLayout layout, out RectangleF rect)
    {
        rect = CreativeCatalogLayout.GetDestroySlotRect(in layout);
        return rect.Contains(mouse);
    }

    public static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in PlayerModalLayout layout, Vector2? mouse)
    {
        RectangleF rect = CreativeCatalogLayout.GetDestroySlotRect(in layout);
        bool hover = mouse is { } point && rect.Contains(point);
        skin.DrawSlot(spriteBatch, in rect, hover ? s_hoverFill : UiPalette.DangerFill, hover ? UiPalette.BorderActive : Edge);
    }

    public static void DrawCross(GeometryBatch batch, in PlayerModalLayout layout)
    {
        RectangleF rect = CreativeCatalogLayout.GetDestroySlotRect(in layout);
        Vector2 center = new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f));
        float half = MathF.Round(10f * layout.Scale);
        float thickness = MathF.Max(2.5f, 3.2f * layout.Scale);
        batch.DrawLine(new Vector2(center.X - half, center.Y - half), new Vector2(center.X + half, center.Y + half), s_crossFill, thickness);
        batch.DrawLine(new Vector2(center.X + half, center.Y - half), new Vector2(center.X - half, center.Y + half), s_crossFill, thickness);
    }
}
