// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Inventory.Bags;

/// <summary>The faint shape in an empty worn slot that says what goes there.</summary>
internal static class WornSlotOutline
{
    /// <summary>Draws the outline of worn slot <paramref name="armorIndex"/>; past the four armor pieces it is a ring.</summary>
    public static void Draw(GeometryBatch batch, in RectangleF rect, int armorIndex)
    {
        float cx = rect.X + (rect.Width * 0.5f);
        float cy = rect.Y + (rect.Height * 0.5f);
        float u = rect.Width / 46f;
        ColorRgba ghost = UiPalette.SocketSilhouette;

        if (armorIndex is < 0 or >= 4)
        {
            batch.DrawCircle(new Vector2(cx, cy + (1f * u)), 8f * u, ghost, 16, MathF.Max(2f, 3f * u));
            batch.FillCircle(new Vector2(cx, cy - (9f * u)), 3f * u, ghost, 8);
            return;
        }

        switch (armorIndex)
        {
            case 0: // Helmet
                batch.FillRectangle(new RectangleF(cx - (10f * u), cy - (9f * u), 20f * u, 12f * u), ghost);
                batch.FillRectangle(new RectangleF(cx - (12f * u), cy + (1f * u), 24f * u, 5f * u), ghost);
                break;
            case 1: // Chestplate
                batch.FillRectangle(new RectangleF(cx - (13f * u), cy - (10f * u), 26f * u, 7f * u), ghost);
                batch.FillRectangle(new RectangleF(cx - (9f * u), cy - (3f * u), 18f * u, 14f * u), ghost);
                break;
            case 2: // Greaves / Legs
                batch.FillRectangle(new RectangleF(cx - (9f * u), cy - (11f * u), 18f * u, 6f * u), ghost);
                batch.FillRectangle(new RectangleF(cx - (9f * u), cy - (5f * u), 7f * u, 16f * u), ghost);
                batch.FillRectangle(new RectangleF(cx + (2f * u), cy - (5f * u), 7f * u, 16f * u), ghost);
                break;
            default: // Boots
                batch.FillRectangle(new RectangleF(cx - (10f * u), cy - (8f * u), 7f * u, 12f * u), ghost);
                batch.FillRectangle(new RectangleF(cx - (12f * u), cy + (3f * u), 10f * u, 6f * u), ghost);
                batch.FillRectangle(new RectangleF(cx + (3f * u), cy - (8f * u), 7f * u, 12f * u), ghost);
                batch.FillRectangle(new RectangleF(cx + (2f * u), cy + (3f * u), 10f * u, 6f * u), ghost);
                break;
        }
    }
}
