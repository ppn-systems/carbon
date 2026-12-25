// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Social;

/// <summary>
/// The vector crest of a guild (ADR-060).
/// </summary>
internal static class SocialGlyphs
{
    private static readonly ColorRgba s_crestFill = new(44, 96, 70, 255);
    private static readonly ColorRgba s_crestTrim = new(218, 174, 86, 255);

    internal static void DrawGuildCrest(GeometryBatch batch, Vector2 center)
    {
        batch.FillRectangle(new RectangleF(center.X - 9f, center.Y - 10f, 18f, 12f), s_crestFill);
        batch.FillTriangle(new Vector2(center.X - 9f, center.Y + 2f), new Vector2(center.X + 9f, center.Y + 2f), new Vector2(center.X, center.Y + 12f), s_crestFill);
        batch.DrawLine(new Vector2(center.X - 9f, center.Y - 10f), new Vector2(center.X + 9f, center.Y - 10f), s_crestTrim, 1.5f);
        batch.DrawLine(new Vector2(center.X - 9f, center.Y - 10f), new Vector2(center.X - 9f, center.Y + 2f), s_crestTrim, 1.5f);
        batch.DrawLine(new Vector2(center.X + 9f, center.Y - 10f), new Vector2(center.X + 9f, center.Y + 2f), s_crestTrim, 1.5f);
        batch.DrawLine(new Vector2(center.X - 9f, center.Y + 2f), new Vector2(center.X, center.Y + 12f), s_crestTrim, 1.5f);
        batch.DrawLine(new Vector2(center.X + 9f, center.Y + 2f), new Vector2(center.X, center.Y + 12f), s_crestTrim, 1.5f);
        batch.FillRectangle(new RectangleF(center.X - 1f, center.Y - 6f, 2f, 10f), s_crestTrim);
        batch.FillRectangle(new RectangleF(center.X - 4f, center.Y - 3f, 8f, 2f), s_crestTrim);
    }
}
