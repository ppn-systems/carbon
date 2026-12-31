// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Status.Vitals;

/// <summary>The room indicator on the rest tile (ADR-092 D6): a small house, with one dot under it per cosiness level.</summary>
internal static class CosinessBadge
{
    private const int MaxLevel = 3;

    private static readonly ColorRgba s_ink = new(44, 30, 10);

    internal static void DrawGeometry(GeometryBatch batch, byte level, in RectangleF badge)
    {
        if (level == 0)
        {
            return;
        }

        batch.FillRectangle(new RectangleF(badge.X - 1f, badge.Y - 1f, badge.Width + 2f, badge.Height + 2f), MeterPainter.Rim);
        batch.FillRectangle(in badge, UiPalette.TextWarm);

        // Roof in three steps, the walls under it.
        batch.FillRectangle(new RectangleF(badge.X + 4f, badge.Y + 1f, 2f, 1f), s_ink);
        batch.FillRectangle(new RectangleF(badge.X + 3f, badge.Y + 2f, 4f, 1f), s_ink);
        batch.FillRectangle(new RectangleF(badge.X + 1f, badge.Y + 3f, 8f, 1f), s_ink);
        batch.FillRectangle(new RectangleF(badge.X + 2f, badge.Y + 4f, 6f, 3f), s_ink);
        for (int i = 0; i < level && i < MaxLevel; i++)
        {
            batch.FillRectangle(new RectangleF(badge.X + 1f + (i * 3f), badge.Y + 8f, 2f, 1f), s_ink);
        }
    }
}
