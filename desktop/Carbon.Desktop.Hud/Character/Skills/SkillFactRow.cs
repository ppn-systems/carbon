// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Common.Labels;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Character.Skills;

/// <summary>Draws one fact of a skill in a text pass: the word at the left, the value and what it becomes at the right.</summary>
internal static class SkillFactRow
{
    private const float ArrowRoom = 16f;

    public static void Draw(in HudWindowFrame f, in RectangleF row, in SkillFact fact, UiGlyphQueue signs)
    {
        string label = GameText.Get(fact.Label);
        float scale = Width(in f, label, UiMetrics.BodyScale) + Needed(in f, in fact, UiMetrics.BodyScale) + UiMetrics.Space2 <= row.Width
            ? UiMetrics.BodyScale
            : UiMetrics.CaptionScale;
        float right = row.Right;
        ColorRgba now = fact.IsEffect ? EnchantGlint.Violet : UiPalette.TextPrimary;
        // An effect too long for its row is written without the word: its colour says what it is.
        if (!fact.IsEffect || Width(in f, label, scale) + Needed(in f, in fact, scale) + UiMetrics.Space2 <= row.Width)
        {
            f.SpriteBatch.DrawOutlinedString(f.Font, label, new Vector2(row.X, row.Y), UiPalette.TextMuted, UiPalette.TextOutline, scale);
        }

        if (fact.Next.Length > 0)
        {
            right -= Width(in f, fact.Next, scale);
            f.SpriteBatch.DrawOutlinedString(f.Font, fact.Next, new Vector2(right, row.Y), UiPalette.SuccessText, UiPalette.TextOutline, scale);
            right -= ArrowRoom;
            signs.Add(UiPixelGlyph.ArrowRight, new Vector2(right + (ArrowRoom * 0.5f), row.Y + (row.Height * 0.4f)), UiPalette.TextMuted);
        }

        right -= Width(in f, fact.Now, scale);
        f.SpriteBatch.DrawOutlinedString(f.Font, fact.Now, new Vector2(right, row.Y), now, UiPalette.TextOutline, scale);
    }

    /// <summary>Gets the width the values of <paramref name="fact"/> take.</summary>
    internal static float Needed(in HudWindowFrame f, in SkillFact fact, float scale) =>
        Width(in f, fact.Now, scale) + (fact.Next.Length > 0 ? ArrowRoom + Width(in f, fact.Next, scale) : 0f);

    private static float Width(in HudWindowFrame f, string text, float scale) => f.Font.MeasureString(text, scale: scale).Width;
}
