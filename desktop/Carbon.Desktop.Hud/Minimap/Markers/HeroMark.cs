// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Minimap.Markers;

/// <summary>
/// The hero on both maps: a stepped, notched ember arrow in cells, lit on the half that faces the upper left, with a
/// near-black outline.
/// </summary>
internal static class HeroMark
{
    public const float WorldMapSize = 22f;
    public const float MinimapSize = 16f;

    public static readonly ColorRgba Ember = UiPalette.Ember;
    public static readonly ColorRgba EmberLit = new(246, 178, 107, 255);

    private const float Cell = 2f;
    private const int MaxSide = 18;
    private const float HalfWidth = 0.46f;
    private const float NotchAt = -0.18f;

    /// <summary>Draws the arrow of length <paramref name="size"/> pointing along <paramref name="facing"/> (south when unknown).</summary>
    public static void Draw(GeometryBatch batch, Vector2 center, Vector2 facing, float size)
    {
        Vector2 ahead = facing.LengthSquared() > 1e-6f ? Vector2.Normalize(facing) : new Vector2(0f, 1f);
        Vector2 side = new(-ahead.Y, ahead.X);
        float litSign = side.X + side.Y < 0f ? 1f : -1f;
        int cells = Math.Min(MaxSide, (int)MathF.Ceiling(size / Cell) + 4);
        Vector2 corner = new(MathF.Round(center.X - (cells * Cell * 0.5f)), MathF.Round(center.Y - (cells * Cell * 0.5f)));
        Span<bool> inside = stackalloc bool[MaxSide * MaxSide];
        for (int row = 0; row < cells; row++)
        {
            for (int column = 0; column < cells; column++)
            {
                Vector2 at = corner + new Vector2((column + 0.5f) * Cell, (row + 0.5f) * Cell) - center;
                inside[(row * MaxSide) + column] = IsArrow(Vector2.Dot(at, ahead) / size, Vector2.Dot(at, side) / size);
            }
        }

        for (int row = 0; row < cells; row++)
        {
            for (int column = 0; column < cells; column++)
            {
                RectangleF box = new(corner.X + (column * Cell), corner.Y + (row * Cell), Cell, Cell);
                if (inside[(row * MaxSide) + column])
                {
                    float across = Vector2.Dot(new Vector2(box.X + (Cell * 0.5f), box.Y + (Cell * 0.5f)) - center, side);
                    batch.FillRectangle(in box, across * litSign >= 0f ? EmberLit : Ember);
                }
                else if (Borders(inside, column, row, cells))
                {
                    batch.FillRectangle(in box, CellArt.Outline);
                }
            }
        }
    }

    // In arrow lengths: tip at +0.5, wings at -0.5, the back notched in to NotchAt.
    private static bool IsArrow(float along, float across)
    {
        float wide = MathF.Abs(across);
        if (along > 0.5f || along < -0.5f || wide > HalfWidth * (0.5f - along))
        {
            return false;
        }

        // Behind the notch only the two wings remain.
        return along >= NotchAt || wide >= HalfWidth * (NotchAt - along) / (NotchAt + 0.5f);
    }

    private static bool Borders(ReadOnlySpan<bool> inside, int column, int row, int cells)
    {
        for (int y = Math.Max(0, row - 1); y <= Math.Min(cells - 1, row + 1); y++)
        {
            for (int x = Math.Max(0, column - 1); x <= Math.Min(cells - 1, column + 1); x++)
            {
                if (inside[(y * MaxSide) + x])
                {
                    return true;
                }
            }
        }

        return false;
    }
}
