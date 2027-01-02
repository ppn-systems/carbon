// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.App.Ui.Skin;

/// <summary>
/// The two lines of a plate or frame as the mood leaves them: a hairline broken at a few places and an ember line that
/// burns like a coal. Above ground both are the plain lines. Flat fills from the skin atlas, so no draw call is added.
/// </summary>
public static class MoodLines
{
    /// <summary>The width of a cell of the coal, in layout units.</summary>
    public const float CoalCell = 8f;

    /// <summary>The breaks a hairline has once the mood has set in.</summary>
    public const int Breaks = 3;

    /// <summary>The longest break, in layout units.</summary>
    public const float LongestBreak = 10f;

    private const float ShortestBreak = 4f;

    // A line shorter than this keeps whole: a break in it would read as two lines.
    private const float ShortestBroken = 48f;

    /// <summary>Draws the one-unit hairline just inside <paramref name="bounds"/>.</summary>
    public static void Hairline(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF bounds, ColorRgba color)
    {
        ArgumentNullException.ThrowIfNull(skin);
        UnderworldMood mood = skin.Mood;
        if (mood.IsNeutral || bounds.Width < ShortestBroken)
        {
            skin.DrawOutline(spriteBatch, in bounds, color);
            return;
        }

        Span<RectangleF> breaks = stackalloc RectangleF[Breaks];
        BreaksOf(in bounds, breaks);

        // The ring in its four sides, as DrawRing lays them; what lies in a break fades as the mood sets in.
        Side(spriteBatch, skin, new RectangleF(bounds.X, bounds.Y, bounds.Width, 1f), UiSide.Top, breaks[0], color);
        Side(spriteBatch, skin, new RectangleF(bounds.X, bounds.Bottom - 1f, bounds.Width, 1f), UiSide.Bottom, breaks[1], color);
        RectangleF right = new(bounds.Right - 1f, bounds.Y + 1f, 1f, MathF.Max(0f, bounds.Height - 2f));
        Side(spriteBatch, skin, right, UiSide.Right, breaks[2], color);
        skin.DrawFill(spriteBatch, new RectangleF(bounds.X, bounds.Y + 1f, 1f, MathF.Max(0f, bounds.Height - 2f)), color);
    }

    /// <summary>
    /// Gets where the hairline of <paramref name="bounds"/> breaks: one break on the top, the bottom and the right side. The
    /// places go by the size alone, so a card that slides keeps them.
    /// </summary>
    public static void BreaksOf(in RectangleF bounds, Span<RectangleF> breaks)
    {
        uint hash = unchecked(((uint)MathF.Round(bounds.Width) * 0x9E3779B1u) ^ ((uint)MathF.Round(bounds.Height) * 0x85EBCA77u));
        for (int i = 0; i < Breaks; i++)
        {
            hash ^= hash >> 13;
            hash = unchecked((hash * 0x2C1B3C6Du) + 0x297A2D39u);
            hash ^= hash >> 16;
            float length = ShortestBreak + (hash % (uint)(LongestBreak - ShortestBreak + 1f));
            float side = i == 2 ? bounds.Height : bounds.Width;
            float room = MathF.Max(0f, side - (length * 3f));
            float at = length + MathF.Floor(room * ((hash >> 8) % 1000u / 1000f));
            breaks[i] = i switch
            {
                0 => new RectangleF(bounds.X + at, bounds.Y, length, 1f),
                1 => new RectangleF(bounds.X + at, bounds.Bottom - 1f, length, 1f),
                _ => new RectangleF(bounds.Right - 1f, bounds.Y + at, 1f, MathF.Min(length, MathF.Max(0f, bounds.Height - at - 2f))),
            };
        }
    }

    /// <summary>
    /// Draws a line of the ember along the top of <paramref name="bounds"/>, <paramref name="units"/> high: the plain line
    /// above ground, and under it cells that burn each for itself.
    /// </summary>
    public static void Ember(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF bounds, float units, ColorRgba color)
    {
        ArgumentNullException.ThrowIfNull(skin);
        UnderworldMood mood = skin.Mood;
        if (mood.IsNeutral)
        {
            skin.DrawEdge(spriteBatch, in bounds, UiSide.Top, units, color);
            return;
        }

        int cells = (int)MathF.Ceiling(bounds.Width / CoalCell);
        for (int i = 0; i < cells; i++)
        {
            float x = bounds.X + (i * CoalCell);
            RectangleF cell = new(x, bounds.Y, MathF.Min(CoalCell, bounds.Right - x), bounds.Height);
            skin.DrawEdge(spriteBatch, in cell, UiSide.Top, units, mood.Coal(color, i));
        }
    }

    private static void Side(SpriteBatch spriteBatch, NineSliceUiSkin skin, RectangleF line, UiSide side, RectangleF gap, ColorRgba color)
    {
        bool down = side == UiSide.Right;
        float start = down ? gap.Y : gap.X;
        float length = down ? gap.Height : gap.Width;
        float from = down ? line.Y : line.X;
        float end = down ? line.Bottom : line.Right;
        skin.DrawFill(spriteBatch, down ? line with { Height = MathF.Max(0f, start - from) } : line with { Width = MathF.Max(0f, start - from) }, color);
        float after = start + length;
        skin.DrawFill(
            spriteBatch,
            down ? new RectangleF(line.X, after, line.Width, MathF.Max(0f, end - after)) : new RectangleF(after, line.Y, MathF.Max(0f, end - after), line.Height),
            color);
        float faded = 1f - skin.Mood.Depth;
        if (faded > 0f)
        {
            skin.DrawFill(spriteBatch, in gap, color.WithAlphaFactor(faded));
        }
    }
}
