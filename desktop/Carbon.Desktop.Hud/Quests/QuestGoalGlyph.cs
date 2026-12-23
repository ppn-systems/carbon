// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Quests;

/// <summary>The gold diamond that marks the accepted quest's goal on the minimap and the world map (ADR-107 D6).</summary>
internal static class QuestGoalGlyph
{
    /// <summary>Gets the colour of the marker.</summary>
    internal static ColorRgba Color { get; } = new(250, 204, 21, 255);

    private static readonly ColorRgba s_outline = new(17, 14, 4, 235);

    /// <summary>Draws the diamond centred on <paramref name="center"/>.</summary>
    internal static void Draw(GeometryBatch batch, Vector2 center, float radius)
    {
        Diamond(batch, center, radius + 1.6f, s_outline);
        Diamond(batch, center, radius, Color);
        batch.FillCircle(center, radius * 0.28f, s_outline, 8);
    }

    private static void Diamond(GeometryBatch batch, Vector2 c, float r, ColorRgba color)
    {
        Vector2 top = c + new Vector2(0f, -r);
        Vector2 bottom = c + new Vector2(0f, r);
        batch.FillTriangle(top, c + new Vector2(r, 0f), bottom, color);
        batch.FillTriangle(top, bottom, c + new Vector2(-r, 0f), color);
    }
}
