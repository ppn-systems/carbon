// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Scenes.Browsing;

/// <summary>The sign of the place the balloon lands: a small balloon standing over the point.</summary>
internal static class LandingSign
{
    private static readonly ColorRgba s_ink = new(20, 14, 18, 255);
    private static readonly ColorRgba s_cloth = new(232, 84, 62, 255);
    private static readonly ColorRgba s_stripe = new(250, 222, 150, 255);
    private static readonly ColorRgba s_basket = new(150, 102, 62, 255);

    /// <summary>Draws the sign with its foot on <paramref name="at"/>; at scale 1 it is about 30 units tall.</summary>
    public static void Draw(GeometryBatch batch, Vector2 at, float scale)
    {
        Vector2 balloon = at + (new Vector2(0f, -20f) * scale);
        batch.FillCircle(balloon, 10.5f * scale, s_ink, segments: 24);
        batch.FillTriangle(balloon + (new Vector2(-9f, 4f) * scale), balloon + (new Vector2(9f, 4f) * scale), at + (new Vector2(0f, -4f) * scale), s_ink);
        batch.FillCircle(balloon, 9f * scale, s_cloth, segments: 24);
        batch.FillTriangle(balloon + (new Vector2(-7.5f, 4.5f) * scale), balloon + (new Vector2(7.5f, 4.5f) * scale), at + (new Vector2(0f, -6f) * scale), s_cloth);
        batch.FillTriangle(balloon + (new Vector2(0f, -9f) * scale), balloon + (new Vector2(-3.5f, 4f) * scale), balloon + (new Vector2(3.5f, 4f) * scale), s_stripe);
        batch.FillTriangle(balloon + (new Vector2(-3.5f, 4f) * scale), balloon + (new Vector2(3.5f, 4f) * scale), at + (new Vector2(0f, -7f) * scale), s_stripe);
        batch.FillRectangle(new RectangleF(at.X - (4.5f * scale), at.Y - (6f * scale), 9f * scale, 7f * scale), s_ink);
        batch.FillRectangle(new RectangleF(at.X - (3f * scale), at.Y - (4.5f * scale), 6f * scale, 4f * scale), s_basket);
    }
}
