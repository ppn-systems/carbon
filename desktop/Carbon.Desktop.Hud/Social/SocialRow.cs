// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Social;

/// <summary>
/// The 44u row of a person, an offer or a guild: a 20u sign column, so that every name starts at one x, two lines of text
/// and room at the right end for a status or buttons.
/// </summary>
internal static class SocialRow
{
    public const float SignInset = 6f;
    public const float SignWidth = 20f;
    public const float TextInset = SignInset + SignWidth + UiMetrics.Space1;

    private const float PresenceSide = 8f;
    private const int GlyphGrow = 2;
    private const float TitleTop = 5f;
    private const float SubTop = 25f;

    private static readonly ColorRgba s_leader = new(224, 202, 152, 255);
    private static readonly ColorRgba s_officer = new(186, 206, 232, 255);

    public static float TextX(in RectangleF row) => row.X + TextInset;

    public static RectangleF SignRect(in RectangleF row) => new(row.X + SignInset, row.Y, SignWidth, row.Height);

    public static void Draw(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF row, bool hover, bool chosen)
    {
        ArgumentNullException.ThrowIfNull(skin);
        skin.Requests.ControlSink?.Add(row);
        UiRow.Draw(spriteBatch, skin, in row, hover, chosen);
    }

    public static void DrawSign(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF row, SocialSign sign, bool online = true)
    {
        ArgumentNullException.ThrowIfNull(skin);
        RectangleF column = SignRect(in row);
        Vector2 middle = new(column.X + (column.Width * 0.5f), column.Y + (column.Height * 0.5f));
        if (sign is SocialSign.Online or SocialSign.Offline)
        {
            // Shape and colour: a filled square is here, a hollow one is away.
            RectangleF mark = new(MathF.Floor(middle.X - (PresenceSide * 0.5f)), MathF.Floor(middle.Y - (PresenceSide * 0.5f)), PresenceSide, PresenceSide);
            if (sign == SocialSign.Online)
            {
                skin.DrawFill(spriteBatch, in mark, UiPalette.SuccessText);
            }
            else
            {
                skin.DrawRing(spriteBatch, in mark, 1f, UiPalette.TextMuted);
            }

            return;
        }

        if (sign == SocialSign.None)
        {
            return;
        }

        (UiPixelGlyph glyph, ColorRgba color) = sign switch
        {
            SocialSign.Leader => (UiPixelGlyph.Crown, s_leader),
            SocialSign.Officer => (UiPixelGlyph.Chevron, s_officer),
            SocialSign.Friend => (UiPixelGlyph.Plus, UiPalette.TextPrimary),
            SocialSign.Party => (UiPixelGlyph.Person, UiPalette.TextPrimary),
            SocialSign.Guild => (UiPixelGlyph.Flag, s_leader),
            SocialSign.Blocked or SocialSign.None or SocialSign.Online or SocialSign.Offline or _ => (UiPixelGlyph.Cross, UiPalette.TextMuted),
        };
        UiPixelGlyphs.Draw(spriteBatch, skin, glyph, middle, online ? color : UiPalette.TextMuted, GlyphGrow);
    }

    /// <summary>Draws the name and the line under it, and offers the whole of a cut name as a tooltip.</summary>
    public static void DrawLines(
        SpriteBatch spriteBatch,
        BitmapFont font,
        in RectangleF row,
        float right,
        string title,
        ColorRgba titleColor,
        string sub,
        SocialPointer pointer)
    {
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(pointer);
        float x = TextX(in row);
        float width = MathF.Max(40f, right - x);
        UiText.DrawTruncatedOutlinedString(
            spriteBatch, font, title, new Vector2(x, row.Y + TitleTop), width, titleColor, UiPalette.TextOutline, UiMetrics.BodyScale);
        pointer.OfferCutText(title, font.MeasureString(title, TextLayoutOptions.Default, UiMetrics.BodyScale).Width, width, in row);
        UiText.DrawTruncatedOutlinedString(
            spriteBatch, font, sub, new Vector2(x, row.Y + SubTop), width, UiPalette.TextMuted, UiPalette.TextOutline, UiMetrics.CaptionScale);
    }

    /// <summary>The width of a status at the right end of a row, with its margin.</summary>
    public static float StatusWidth(BitmapFont font, string status)
    {
        ArgumentNullException.ThrowIfNull(font);
        return MathF.Ceiling(font.MeasureString(status, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width) + UiMetrics.Space2;
    }

    public static void DrawStatus(SpriteBatch spriteBatch, BitmapFont font, in RectangleF row, string status, ColorRgba color)
    {
        ArgumentNullException.ThrowIfNull(font);
        float width = StatusWidth(font, status) - UiMetrics.Space2;
        Vector2 at = new(
            MathF.Floor(row.Right - UiMetrics.Space2 - width),
            MathF.Floor(row.Y + ((row.Height - (font.LineHeight * UiMetrics.CaptionScale)) * 0.5f)));
        spriteBatch.DrawOutlinedString(font, status, at, color, UiPalette.TextOutline, UiMetrics.CaptionScale);
    }
}
