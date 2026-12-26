// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Hud.Character;

/// <summary>
/// Draws the pixel skill icons of <see cref="SkillIconPixels"/> in the skill's own hue, as horizontal runs at a whole
/// number of pixels per cell, and resolves accent colors for active and passive skills. Allocates nothing.
/// </summary>
internal static class SkillGlyphRenderer
{
    /// <summary>Pixels per cell at scale 1.</summary>
    private const float CellAtScaleOne = 2f;

    /// <summary>Brightness of the icon of a skill that is not ready or not learned.</summary>
    internal const float DimmedBrightness = 0.45f;

    private static readonly ColorRgba s_outline = new(15, 23, 42, 255);
    private static readonly ColorRgba s_warm = new(255, 246, 200, 255);
    private static readonly ColorRgba s_cool = new(42, 31, 92, 255);
    private static readonly ColorRgba s_masterLight = new(254, 240, 138, 255);
    private static readonly ColorRgba s_white = new(255, 255, 255, 255);

    internal static ColorRgba ResolveAccentColor(SkillDefinition skill) =>
        ParseHexColor(skill.AccentHex, UiPalette.BorderActive);

    /// <summary>Gets the side of one cell in pixels at <paramref name="scale"/>.</summary>
    internal static int CellPixels(float scale) => Math.Max(1, (int)MathF.Round(CellAtScaleOne * scale));

    /// <summary>Gets the side of a whole icon in pixels at <paramref name="scale"/>.</summary>
    internal static int IconPixels(float scale) => SkillIconPixels.Size * CellPixels(scale);

    /// <summary>Gets the side of a slot of <paramref name="designSize"/> at <paramref name="scale"/>, grown to hold the icon with a pixel around it.</summary>
    internal static float SlotPixels(float designSize, float scale) =>
        MathF.Max(MathF.Round(designSize * scale), IconPixels(scale) + 2);

    internal static void Draw(
        GeometryBatch batch,
        SkillAnimationArchetype anim,
        Vector2 center,
        ColorRgba accent,
        bool ready,
        byte tier = 1,
        float scale = 1f,
        float white = 0f)
    {
        float brightness = ready ? 1f : DimmedBrightness;
        ColorRgba middle = Scale(accent, brightness);
        ColorRgba light = Scale(tier >= 3 ? s_masterLight : Mix(accent, s_warm, 0.55f), brightness);
        ColorRgba dark = Scale(Mix(accent, s_cool, 0.5f), brightness);
        ColorRgba outline = s_outline;
        if (white > 0f)
        {
            (middle, light, dark) = (Mix(middle, s_white, white), Mix(light, s_white, white), Mix(dark, s_white, white));
        }

        int cell = CellPixels(scale);
        float left = MathF.Round(center.X - (SkillIconPixels.Size * cell * 0.5f));
        float top = MathF.Round(center.Y - (SkillIconPixels.Size * cell * 0.5f));
        ReadOnlySpan<string> rows = SkillIconPixels.Rows(anim);
        for (int y = 0; y < rows.Length; y++)
        {
            string row = rows[y];
            float py = top + (y * cell);

            // The outline colour lies under each filled stretch of the row; the coloured runs go on top of it.
            for (int x = 0; x < row.Length;)
            {
                int end = x + 1;
                if (row[x] != '.')
                {
                    while (end < row.Length && row[end] != '.')
                    {
                        end++;
                    }

                    batch.FillRectangle(new RectangleF(left + (x * cell), py, (end - x) * cell, cell), outline);
                }

                x = end;
            }

            for (int x = 0; x < row.Length;)
            {
                char value = row[x];
                int end = x + 1;
                while (end < row.Length && row[end] == value)
                {
                    end++;
                }

                if (value is 'L' or 'M' or 'D')
                {
                    batch.FillRectangle(
                        new RectangleF(left + (x * cell), py, (end - x) * cell, cell),
                        value == 'L' ? light : value == 'M' ? middle : dark);
                }

                x = end;
            }
        }
    }

    // "#RRGGBB", the '#' optional and the spaces around it ignored; anything else answers the fallback.
    private static ColorRgba ParseHexColor(string? hex, ColorRgba fallback)
    {
        ReadOnlySpan<char> span = hex.AsSpan().Trim();
        if (span.Length > 0 && span[0] == '#')
        {
            span = span[1..];
        }

        return span.Length == 6
            && byte.TryParse(span[..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte r)
            && byte.TryParse(span.Slice(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte g)
            && byte.TryParse(span.Slice(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte b)
            ? new ColorRgba(r, g, b, 255)
            : fallback;
    }

    private static ColorRgba Mix(ColorRgba a, ColorRgba b, float t) => new(
        (byte)(a.R + ((b.R - a.R) * t)),
        (byte)(a.G + ((b.G - a.G) * t)),
        (byte)(a.B + ((b.B - a.B) * t)),
        255);

    private static ColorRgba Scale(ColorRgba color, float brightness) => new(
        (byte)(color.R * brightness),
        (byte)(color.G * brightness),
        (byte)(color.B * brightness),
        255);
}
