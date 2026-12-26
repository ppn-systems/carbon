// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Enhancement;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>
/// The odds of one attempt: one bar with a part for each outcome, and under it each outcome's word and percent.
/// </summary>
internal sealed class ForgeOddsBar
{
    private static readonly string[] s_words = ["forge.chance.success", "forge.chance.no_change", "forge.chance.downgrade", "forge.chance.destroy"];
    private static readonly ColorRgba[] s_colors = [ForgeOutcomeStyle.Success, ForgeOutcomeStyle.NoChange, ForgeOutcomeStyle.Downgrade, ForgeOutcomeStyle.Destroy];

    private readonly CachedLabel<(int Permille, int Version)>[] _percents = CachedLabel<(int Permille, int Version)>.Rows(4);

    /// <summary>Gets the part of <paramref name="bar"/> outcome <paramref name="index"/> fills; the parts add to the whole bar.</summary>
    internal static RectangleF PartRect(in RectangleF bar, in (int Success, int NoChange, int Downgrade, int Destroy) odds, int index)
    {
        int before = 0;
        for (int i = 0; i < index; i++)
        {
            before += Weight(in odds, i);
        }

        float from = MathF.Round(bar.Width * before / EnhancementTable.WeightTotal);
        float to = MathF.Round(bar.Width * (before + Weight(in odds, index)) / EnhancementTable.WeightTotal);
        return new RectangleF(bar.X + from, bar.Y, to - from, bar.Height);
    }

    public static void Draw(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF bar, in (int Success, int NoChange, int Downgrade, int Destroy) odds)
    {
        ArgumentNullException.ThrowIfNull(skin);
        for (int i = 0; i < s_colors.Length; i++)
        {
            RectangleF part = PartRect(in bar, in odds, i);
            if (part.Width > 0f)
            {
                skin.DrawFill(spriteBatch, in part, s_colors[i]);
            }
        }
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, float ox, float oy, in (int Success, int NoChange, int Downgrade, int Destroy) odds)
    {
        for (int i = 0; i < s_words.Length; i++)
        {
            int permille = Weight(in odds, i);
            RectangleF cell = EnhanceLayout.GetOddsLabelRect(ox, oy, i);
            RectangleF word = new(cell.X, cell.Y, cell.Width, cell.Height * 0.5f);
            RectangleF share = new(cell.X, word.Bottom, cell.Width, cell.Height * 0.5f);
            UiText.DrawCenteredTruncatedText(
                spriteBatch, font, GameText.Get(s_words[i]), in word, word.Width - 2f, UiPalette.TextMuted, UiPalette.TextOutline, UiMetrics.CaptionScale);
            UiText.DrawCenteredTruncatedText(
                spriteBatch,
                font,
                _percents[i].Get((Permille: permille, GameText.Current.Version), static p => GameText.Numbers.Percent(p.Permille / 10d, 1)),
                in share,
                share.Width - 2f,
                permille > 0 ? s_colors[i] : UiPalette.TextMuted,
                UiPalette.TextOutline,
                UiMetrics.CaptionScale);
        }
    }

    private static int Weight(in (int Success, int NoChange, int Downgrade, int Destroy) odds, int index) => index switch
    {
        0 => odds.Success,
        1 => odds.NoChange,
        2 => odds.Downgrade,
        _ => odds.Destroy,
    };
}
