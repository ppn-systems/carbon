// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Ui.Menu.Widgets.Emblems;

/// <summary>
/// The game's name on the menus (docs/art/menu-ui.md rule 2): a solid lit serif with a rim and a drop shadow, over an
/// ember line with a diamond.
/// </summary>
internal static class TitleWordmark
{
    /// <summary>The scale the name is drawn at.</summary>
    public const float NameScale = 3f;

    /// <summary>Units from the top of the name to the ember line.</summary>
    public const float LineOffset = 62f;

    /// <summary>Units from the top of the name to the middle of the line under the ember line.</summary>
    public const float SubtitleOffset = 72f;

    private const float Rise = 10f;
    private const float ShadowOffsetY = 6f;
    private const float OutlineRadius = 3f;
    private const int OutlineCopies = 16;
    private const float LineWidth = 220f;
    private const int LineSegments = 22;

    private static readonly ColorRgba s_shadow = new(0, 0, 0, 120);
    private static readonly ColorRgba s_outline = new(11, 14, 20, 255);
    private static readonly ColorRgba s_rim = new(122, 74, 36, 255);
    private static readonly ColorRgba s_face = new(230, 201, 136, 255);
    private static readonly ColorRgba s_light = new(255, 240, 196, 255);
    private static readonly ColorRgba s_diamondLight = new(242, 154, 85, 255);

    /// <summary>Draws the name and its ember line centred on <paramref name="centerX"/> in a skin pass.</summary>
    /// <param name="spriteBatch">The begun sprite batch.</param>
    /// <param name="skin">The skin the line is filled from.</param>
    /// <param name="font">The display title font.</param>
    /// <param name="title">The name.</param>
    /// <param name="centerX">Middle of the name.</param>
    /// <param name="top">Top of the name when it has arrived.</param>
    /// <param name="arrival">How far it has arrived; it rises and fades in from 0 to 1.</param>
    public static void Draw(
        SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, string title, float centerX, float top, float arrival = 1f)
    {
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(font);
        if (arrival <= 0f)
        {
            return;
        }

        float y = top + MathF.Round((1f - arrival) * Rise);
        DrawName(spriteBatch, font, title, centerX, y, arrival);
        DrawLine(spriteBatch, skin, MathF.Floor(centerX), y + LineOffset, arrival);
    }

    /// <summary>Draws the name alone, without its ember line, centred on <paramref name="centerX"/>.</summary>
    /// <param name="spriteBatch">The begun sprite batch.</param>
    /// <param name="font">The display title font.</param>
    /// <param name="title">The name.</param>
    /// <param name="centerX">Middle of the name.</param>
    /// <param name="top">Top of the name.</param>
    /// <param name="opacity">Opacity from 0 to 1.</param>
    public static void DrawName(SpriteBatch spriteBatch, BitmapFont font, string title, float centerX, float top, float opacity = 1f)
    {
        ArgumentNullException.ThrowIfNull(font);
        TextMeasureOutcome measure = font.MeasureString(title, TextLayoutOptions.Default, NameScale);
        Vector2 at = new(MathF.Floor(centerX - (measure.Width * 0.5f)), top);

        Copy(spriteBatch, font, title, at + new Vector2(0f, ShadowOffsetY), s_shadow, opacity);
        for (int i = 0; i < OutlineCopies; i++)
        {
            (float sin, float cos) = MathF.SinCos(i * MathF.Tau / OutlineCopies);
            Copy(spriteBatch, font, title, at + new Vector2(cos * OutlineRadius, sin * OutlineRadius), s_outline, opacity);
        }

        Copy(spriteBatch, font, title, at + new Vector2(0f, 2f), s_rim, opacity);
        Copy(spriteBatch, font, title, at + new Vector2(0f, -1f), s_light, opacity);
        Copy(spriteBatch, font, title, at, s_face, opacity);
    }

    private static void Copy(SpriteBatch spriteBatch, BitmapFont font, string title, Vector2 at, ColorRgba color, float arrival) =>
        spriteBatch.DrawString(font, title, at, color.WithAlphaFactor(arrival), NameScale);

    // An ember line that fades out to both ends, with a stepped diamond in the middle.
    private static void DrawLine(SpriteBatch spriteBatch, NineSliceUiSkin skin, float centerX, float y, float arrival)
    {
        float segment = LineWidth / LineSegments;
        float left = centerX - (LineWidth * 0.5f);
        for (int i = 0; i < LineSegments; i++)
        {
            float fromMiddle = MathF.Abs(i + 0.5f - (LineSegments * 0.5f)) / (LineSegments * 0.5f);
            float strength = 1f - (fromMiddle * fromMiddle);
            skin.DrawFill(spriteBatch, new RectangleF(left + (i * segment), y, segment, 2f), UiPalette.Ember.WithAlphaFactor(strength * arrival));
        }

        for (int row = 0; row < 8; row++)
        {
            float half = 1f + MathF.Min(row, 7 - row);
            ColorRgba color = row < 4 ? s_diamondLight : UiPalette.EmberDark;
            skin.DrawFill(spriteBatch, new RectangleF(centerX - half, y - 3f + row, half * 2f, 1f), color.WithAlphaFactor(arrival));
        }
    }
}
