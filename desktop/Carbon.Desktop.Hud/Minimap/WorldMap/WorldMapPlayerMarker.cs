// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Minimap.WorldMap;

/// <summary>The player's own arrow on the World Map: 16 by 18 units with a near-black outline, lit from the left.</summary>
internal static class WorldMapPlayerMarker
{
    public const float Width = 16f;
    public const float Height = 18f;

    private static readonly ColorRgba s_outline = new(15, 23, 42, 255);
    private static readonly ColorRgba s_lit = new(255, 255, 255, 255);
    private static readonly ColorRgba s_shade = new(176, 190, 212, 255);

    public static void Draw(GeometryBatch batch, Vector2 center, Vector2 facing)
    {
        Vector2 ahead = facing.LengthSquared() > 1e-6f ? Vector2.Normalize(facing) : new Vector2(0f, 1f);
        Vector2 right = new(-ahead.Y, ahead.X);
        Vector2 tip = center + (ahead * (Height * 0.5f));
        Vector2 back = center - (ahead * (Height * 0.5f));
        Vector2 left = back - (right * (Width * 0.5f));
        Vector2 rightWing = back + (right * (Width * 0.5f));
        Vector2 notch = center - (ahead * 4f);
        batch.FillTriangle(tip, left, notch, s_outline);
        batch.FillTriangle(tip, notch, rightWing, s_outline);

        Vector2 innerTip = center + (ahead * 5f);
        Vector2 innerBack = center - (ahead * 6.8f);
        Vector2 innerNotch = center - (ahead * 2f);
        batch.FillTriangle(innerTip, innerBack - (right * 5f), innerNotch, s_lit);
        batch.FillTriangle(innerTip, innerNotch, innerBack + (right * 5f), s_shade);
    }
}
