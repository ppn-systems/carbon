// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Common.Labels;

/// <summary>
/// The words of a material's compact item row, for crafting and the forge alike: the name, and have and need at the right.
/// Only a material that is short has the pixel cross, a marked count and, where there is room, where to find it.
/// </summary>
internal static class MaterialRow
{
    /// <summary>The colour of a material that is short.</summary>
    internal static readonly ColorRgba Missing = new(240, 82, 82, 255);

    private const float NameLeft = 32f;
    private const float NoteLead = 8f;
    private const float NoteMin = 40f;

    public static void DrawText(
        SpriteBatch spriteBatch,
        UiGlyphQueue signs,
        NineSliceUiSkin skin,
        BitmapFont font,
        in RectangleF row,
        string name,
        string count,
        bool enough,
        string note = "",
        bool quiet = false,
        bool mutedName = false)
    {
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(note);
        float countLeft = MathF.Floor(row.Right - UiMetrics.Space1 - font.MeasureString(count, TextLayoutOptions.Default, UiMetrics.BodyScale).Width);
        float textY = MathF.Floor(row.Y + ((row.Height - (font.LineHeight * UiMetrics.BodyScale)) * 0.5f));
        spriteBatch.DrawOutlinedString(font, count, new Vector2(countLeft, textY), enough ? UiPalette.SuccessText : quiet ? UiPalette.TextMuted : Missing, UiPalette.TextOutline, UiMetrics.BodyScale);
        float nameRight = countLeft - UiMetrics.Space2;
        if (!enough)
        {
            float side = UiPixelGlyphs.Side(skin.PixelScale);
            Vector2 cross = new(MathF.Floor(countLeft - UiMetrics.Space1 - (side * 0.5f)), MathF.Floor(row.Y + (row.Height * 0.5f)));
            signs.Add(UiPixelGlyph.Cross, cross, Missing);
            nameRight = countLeft - side - (UiMetrics.Space1 * 2f);
        }

        float left = row.X + NameLeft;
        UiText.DrawTruncatedOutlinedString(spriteBatch, font, name, new Vector2(left, textY), nameRight - left, mutedName && !enough ? UiPalette.TextMuted : UiPalette.TextPrimary, UiPalette.TextOutline, UiMetrics.BodyScale);
        if (enough || note.Length == 0)
        {
            return;
        }

        float noteLeft = left + MathF.Min(nameRight - left, font.MeasureString(name, TextLayoutOptions.Default, UiMetrics.BodyScale).Width) + NoteLead;
        if (nameRight - noteLeft > NoteMin)
        {
            UiText.DrawTruncatedOutlinedString(
                spriteBatch, font, note, new Vector2(noteLeft, textY + 1f), nameRight - noteLeft, UiPalette.TextMuted, UiPalette.TextOutline, UiMetrics.CaptionScale);
        }
    }
}
