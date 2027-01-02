// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Tower;

namespace Carbon.App.Hud.Activities.Tower;

/// <summary>
/// The tower itself, drawn in square cells: floor over floor, the passed ones lit, the next dim and those above dark, boss
/// floors wider under a red cloth, the hero's sign beside the highest passed, and behind it a sky that changes with height.
/// </summary>
internal static class TowerPillar
{
    private const float WallW = 132f;
    private const float BossW = 152f;

    private static readonly ColorRgba s_low = new(38, 62, 78, 255);
    private static readonly ColorRgba s_cloudSky = new(44, 70, 116, 255);
    private static readonly ColorRgba s_high = new(24, 30, 66, 255);
    private static readonly ColorRgba s_void = new(9, 9, 24, 255);
    private static readonly ColorRgba s_cloud = new(214, 226, 240, 70);
    private static readonly ColorRgba s_star = new(240, 244, 255, 200);
    private static readonly ColorRgba s_ground = new(52, 78, 46, 255);
    private static readonly ColorRgba s_passed = new(146, 132, 114, 255);
    private static readonly ColorRgba s_next = new(92, 88, 92, 255);
    private static readonly ColorRgba s_dark = new(48, 48, 60, 255);
    private static readonly ColorRgba s_mortar = new(0, 0, 0, 90);
    private static readonly ColorRgba s_light = new(255, 255, 255, 36);
    private static readonly ColorRgba s_lit = new(255, 214, 110, 255);
    private static readonly ColorRgba s_dim = new(120, 150, 180, 255);
    private static readonly ColorRgba s_shut = new(18, 18, 26, 255);
    private static readonly ColorRgba s_cloth = new(170, 46, 52, 255);
    private static readonly ColorRgba s_bone = new(236, 226, 206, 255);
    private static readonly ColorRgba s_door = new(86, 56, 34, 255);
    private static readonly ColorRgba s_hero = new(250, 204, 21, 255);
    private static readonly ColorRgba s_skin = new(236, 190, 150, 255);
    private static readonly ColorRgba s_chosen = new(232, 148, 72, 255);

    /// <summary>Draws one floor in its line of the window.</summary>
    /// <param name="batch">A geometry pass.</param>
    /// <param name="row">The line.</param>
    /// <param name="floor">The floor.</param>
    /// <param name="highest">The highest floor passed.</param>
    /// <param name="chosen">Whether the floor is the chosen one.</param>
    /// <param name="hover">Whether the pointer is on it.</param>
    /// <param name="time">Seconds the sky has drifted; 0 holds it still.</param>
    public static void DrawFloor(GeometryBatch batch, in RectangleF row, int floor, int highest, bool chosen, bool hover, float time)
    {
        ArgumentNullException.ThrowIfNull(batch);
        DrawSky(batch, in row, floor, time);
        bool passed = floor <= highest;
        bool next = floor == highest + 1;
        bool boss = TowerRules.IsBossFloor(floor);
        float width = boss ? BossW : WallW;
        float x = MathF.Floor(row.X + ((row.Width - width) * 0.5f));
        ColorRgba stone = passed ? s_passed : next ? s_next : s_dark;
        batch.FillRectangle(new RectangleF(x, row.Y, width, row.Height), stone);
        batch.FillRectangle(new RectangleF(x, row.Y, width, 2f), s_light);
        batch.FillRectangle(new RectangleF(x, row.Bottom - 2f, width, 2f), s_mortar);

        // Bricks: two courses, their joints shifted against each other.
        batch.FillRectangle(new RectangleF(x, row.Y + 12f, width, 1f), s_mortar);
        for (float joint = 10f; joint < width; joint += 24f)
        {
            batch.FillRectangle(new RectangleF(x + joint, row.Y + 2f, 1f, 10f), s_mortar);
            batch.FillRectangle(new RectangleF(x + MathF.Min(width - 2f, joint + 12f), row.Y + 13f, 1f, 11f), s_mortar);
        }

        ColorRgba glass = passed ? s_lit : next ? s_dim : s_shut;
        float middle = x + MathF.Floor(width * 0.5f);
        DrawWindow(batch, middle - 44f, row.Y + 7f, glass);
        DrawWindow(batch, middle + 36f, row.Y + 7f, glass);
        if (boss)
        {
            DrawCloth(batch, middle, row.Y);
            batch.FillRectangle(new RectangleF(x - 3f, row.Bottom - 4f, width + 6f, 4f), stone);
        }
        else if (floor == 1)
        {
            batch.FillRectangle(new RectangleF(middle - 7f, row.Y + 9f, 14f, 17f), s_door);
            batch.FillRectangle(new RectangleF(middle - 5f, row.Y + 7f, 10f, 2f), s_door);
        }
        else
        {
            DrawWindow(batch, middle - 4f, row.Y + 7f, glass);
        }

        if (floor == highest)
        {
            DrawHero(batch, x + width + 12f, row.Y + 3f);
        }

        if (chosen || hover)
        {
            ColorRgba ring = chosen ? s_chosen : s_light;
            float left = x - 5f;
            float right = x + width + 5f;
            batch.FillRectangle(new RectangleF(left, row.Y, right - left, 2f), ring);
            batch.FillRectangle(new RectangleF(left, row.Bottom - 2f, right - left, 2f), ring);
            batch.FillRectangle(new RectangleF(left, row.Y + 2f, 2f, row.Height - 4f), ring);
            batch.FillRectangle(new RectangleF(right - 2f, row.Y + 2f, 2f, row.Height - 4f), ring);
        }
    }

    /// <summary>Draws the arrow of a button that steps a floor, in square cells.</summary>
    public static void DrawArrow(GeometryBatch batch, Vector2 centre, bool up, ColorRgba color)
    {
        ArgumentNullException.ThrowIfNull(batch);
        for (int line = 0; line < 4; line++)
        {
            float width = 4f + (line * 4f);
            float y = up ? centre.Y - 8f + (line * 4f) : centre.Y + 4f - (line * 4f);
            batch.FillRectangle(new RectangleF(MathF.Floor(centre.X - (width * 0.5f)), MathF.Floor(y), width, 4f), color);
        }
    }

    /// <summary>Gets the colour of the sky at a floor: evening at the foot, through the clouds, into the night.</summary>
    public static ColorRgba Sky(int floor) => floor switch
    {
        <= 10 => s_low,
        <= 40 => Blend(s_low, s_cloudSky, (floor - 10) / 30f),
        <= 70 => Blend(s_cloudSky, s_high, (floor - 40) / 30f),
        <= 100 => Blend(s_high, s_void, (floor - 70) / 30f),
        _ => s_void,
    };

    private static void DrawSky(GeometryBatch batch, in RectangleF row, int floor, float time)
    {
        batch.FillRectangle(in row, Sky(floor));
        uint seed = unchecked((uint)floor * 2654435761u);
        if (floor == 1)
        {
            batch.FillRectangle(new RectangleF(row.X, row.Bottom - 5f, row.Width, 5f), s_ground);
        }

        if (floor is > 8 and <= 60 && (seed >> 7) % 3 == 0)
        {
            // A cloud drifts the width of the sky and comes round again.
            float travel = row.Width - 44f;
            float x = row.X + ((((seed >> 11) % 200) + (time * 3f)) % travel);
            batch.FillRectangle(new RectangleF(MathF.Floor(x), row.Y + 9f, 44f, 8f), s_cloud);
            batch.FillRectangle(new RectangleF(MathF.Floor(x) + 8f, row.Y + 3f, 22f, 6f), s_cloud);
        }

        if (floor <= 45)
        {
            return;
        }

        int stars = floor > 70 ? 5 : 2;
        for (int i = 0; i < stars; i++)
        {
            seed = unchecked((seed * 1103515245u) + 12345u);
            float x = row.X + 4f + ((seed >> 8) % (uint)(row.Width - 8f));
            float y = row.Y + 2f + ((seed >> 20) % (uint)(row.Height - 4f));
            batch.FillRectangle(new RectangleF(x, y, 2f, 2f), s_star);
        }
    }

    private static void DrawWindow(GeometryBatch batch, float x, float y, ColorRgba glass)
    {
        batch.FillRectangle(new RectangleF(x, y + 2f, 8f, 11f), glass);
        batch.FillRectangle(new RectangleF(x + 2f, y, 4f, 2f), glass);
        batch.FillRectangle(new RectangleF(x - 1f, y + 13f, 10f, 2f), s_mortar);
    }

    // The boss floor's red cloth with a skull on it.
    private static void DrawCloth(GeometryBatch batch, float middle, float top)
    {
        batch.FillRectangle(new RectangleF(middle - 11f, top + 2f, 22f, 2f), s_bone);
        batch.FillRectangle(new RectangleF(middle - 9f, top + 4f, 18f, 18f), s_cloth);
        batch.FillRectangle(new RectangleF(middle - 9f, top + 22f, 6f, 3f), s_cloth);
        batch.FillRectangle(new RectangleF(middle + 3f, top + 22f, 6f, 3f), s_cloth);
        batch.FillRectangle(new RectangleF(middle - 5f, top + 8f, 10f, 7f), s_bone);
        batch.FillRectangle(new RectangleF(middle - 3f, top + 15f, 6f, 3f), s_bone);
        batch.FillRectangle(new RectangleF(middle - 3f, top + 10f, 2f, 2f), s_shut);
        batch.FillRectangle(new RectangleF(middle + 1f, top + 10f, 2f, 2f), s_shut);
    }

    // A small climber with a golden helm and a flag.
    private static void DrawHero(GeometryBatch batch, float x, float y)
    {
        batch.FillRectangle(new RectangleF(x + 2f, y, 8f, 5f), s_hero);
        batch.FillRectangle(new RectangleF(x + 3f, y + 5f, 6f, 4f), s_skin);
        batch.FillRectangle(new RectangleF(x + 1f, y + 9f, 10f, 7f), s_cloth);
        batch.FillRectangle(new RectangleF(x + 2f, y + 16f, 3f, 5f), s_shut);
        batch.FillRectangle(new RectangleF(x + 7f, y + 16f, 3f, 5f), s_shut);
        batch.FillRectangle(new RectangleF(x + 13f, y, 2f, 21f), s_bone);
        batch.FillRectangle(new RectangleF(x + 15f, y, 9f, 7f), s_hero);
    }

    private static ColorRgba Blend(ColorRgba from, ColorRgba to, float share) => new(
        (byte)(from.R + ((to.R - from.R) * share)),
        (byte)(from.G + ((to.G - from.G) * share)),
        (byte)(from.B + ((to.B - from.B) * share)),
        255);
}
