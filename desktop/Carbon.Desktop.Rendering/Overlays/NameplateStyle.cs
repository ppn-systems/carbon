// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>Colours and small shapes of the plates over the world (docs/art/hud-ui.md).</summary>
internal static class NameplateStyle
{
    /// <summary>Alpha of the soft quad behind outlined text.</summary>
    public const byte QuadAlpha = 90;

    private const float QuadCorner = 5f;

    /// <summary>A normal name.</summary>
    public static readonly ColorRgba Name = UiPalette.TextPrimary;

    /// <summary>A villager's name (brass).</summary>
    public static readonly ColorRgba Villager = UiPalette.TextWarm;

    /// <summary>Another player's name.</summary>
    public static readonly ColorRgba Player = new(110, 231, 183, 255);

    /// <summary>A pet's name.</summary>
    public static readonly ColorRgba Pet = new(153, 246, 228, 255);

    private static readonly ColorRgba s_weaker = UiPalette.TextMuted;
    private static readonly ColorRgba s_stronger = new(251, 146, 60, 255);
    private static readonly ColorRgba s_farStronger = new(240, 82, 82, 255);

    /// <summary>Gets the colour of a level number against the hero's.</summary>
    public static ColorRgba LevelColor(int monsterLevel, int heroLevel) => (monsterLevel - heroLevel) switch
    {
        <= -3 => s_weaker,
        <= 2 => Name,
        <= 9 => s_stronger,
        _ => s_farStronger,
    };

    /// <summary>Gets how many diamonds mark a rank on a named plate.</summary>
    public static int Diamonds(MonsterRank rank) => rank switch
    {
        MonsterRank.Veteran => 1,
        MonsterRank.Elite or MonsterRank.Champion => 2,
        MonsterRank.Mythic or MonsterRank.Boss => 3,
        MonsterRank.Normal or _ => 0,
    };

    /// <summary>
    /// Fills the dim quad that keeps outlined text readable over any ground: cut corners, and a faint rim around a
    /// stronger middle so it has no hard edge.
    /// </summary>
    public static void DrawSoftQuad(GeometryBatch batch, in RectangleF rect, float alpha, OverlayScale scale)
    {
        float side = scale.Line(2f);
        float edge = scale.Line(1f);
        float corner = scale.Round(QuadCorner);
        RectangleF rim = new(rect.X - side, rect.Y - edge, rect.Width + (side * 2f), rect.Height + (edge * 2f));
        CutRectangle(batch, in rim, corner, QuadAlpha * 0.35f * alpha);
        CutRectangle(batch, in rect, corner, QuadAlpha * 0.7f * alpha);
    }

    /// <summary>Draws a rank diamond with a dark rim; <paramref name="size"/> is the width of the colour.</summary>
    public static void DrawDiamond(GeometryBatch batch, Vector2 centre, float size, ColorRgba fill, float alpha, OverlayScale scale)
    {
        Diamond(batch, centre, (size * 0.5f) + (1.5f * scale.Pixels), Fade(new ColorRgba(10, 14, 24, 245), alpha));
        Diamond(batch, centre, size * 0.5f, Fade(fill, alpha));
    }

    /// <summary>Scales a colour's opacity.</summary>
    public static ColorRgba Fade(ColorRgba color, float alpha) => new(color.R, color.G, color.B, (byte)(color.A * alpha));

    private static void CutRectangle(GeometryBatch batch, in RectangleF rect, float corner, float alpha)
    {
        float c = MathF.Min(corner, rect.Height * 0.5f);
        float right = rect.X + rect.Width;
        float bottom = rect.Y + rect.Height;
        Span<Vector2> points =
        [
            new(rect.X + c, rect.Y),
            new(right - c, rect.Y),
            new(right, rect.Y + c),
            new(right, bottom - c),
            new(right - c, bottom),
            new(rect.X + c, bottom),
            new(rect.X, bottom - c),
            new(rect.X, rect.Y + c),
        ];
        batch.FillConvexPolygon(points, new ColorRgba(8, 12, 20, (byte)alpha));
    }

    private static void Diamond(GeometryBatch batch, Vector2 centre, float radius, ColorRgba color)
    {
        Span<Vector2> points =
        [
            new(centre.X, centre.Y - radius),
            new(centre.X + radius, centre.Y),
            new(centre.X, centre.Y + radius),
            new(centre.X - radius, centre.Y),
        ];
        batch.FillConvexPolygon(points, color);
    }
}
