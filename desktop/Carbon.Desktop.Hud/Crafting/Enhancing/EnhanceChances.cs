// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items.Forge;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Crafting.Forge;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using static Carbon.Desktop.Hud.Crafting.Enhancing.EnhanceLayout;
using static Carbon.Desktop.Hud.Crafting.Forge.ForgeAnvilLayout;

namespace Carbon.Desktop.Hud.Crafting.Enhancing;

/// <summary>The chances beside the anvil: the success large with its name, then a line for each other thing that can happen.</summary>
internal sealed class EnhanceChances
{
    private const float ChanceTop = 112f;

    private readonly CachedLabel<(int Share, int Language)>[] _chances = CachedLabel<(int Share, int Language)>.Rows(ForgeOdds.Outcomes);

    /// <summary>Writes into <paramref name="lines"/> the outcomes other than the success that can happen, and gives how many.</summary>
    internal static int OutcomeLines(ForgeOdds odds, Span<int> lines)
    {
        int count = 0;
        for (int i = 1; i < ForgeOdds.Outcomes; i++)
        {
            if (odds[i] > 0)
            {
                lines[count++] = i;
            }
        }

        return count;
    }

    // The success large with its name, then a line for each other thing that can happen.
    public void Draw(in ForgeFrame frame, ForgeOdds odds)
    {
        int language = GameText.Current.Version;
        RectangleF line = GetNoteRect(frame.Forge.Ox, frame.Forge.Oy, ChanceTop, 24f);
        string success = _chances[0].Get((odds.Success, language), static k => Share(k.Share));
        frame.Window.SpriteBatch.DrawOutlinedString(frame.Window.Font, success, new Vector2(line.X, line.Y), ForgeOutcomeStyle.OutcomeTextColor(EnhancementOutcome.Success), UiPalette.TextOutline, UiMetrics.TitleScale);
        float x = MathF.Floor(line.X + Width(frame.Window.Font, success, UiMetrics.TitleScale) + UiMetrics.Space2);
        UiText.DrawTruncatedOutlinedString(
            frame.Window.SpriteBatch,
            frame.Window.Font,
            GameText.Get("forge.chance.success"),
            new Vector2(x, line.Y + 4f),
            line.Right - x,
            UiPalette.TextPrimary,
            UiPalette.TextOutline,
            UiMetrics.BodyScale);

        Span<int> shown = stackalloc int[ForgeOdds.Outcomes];
        int lines = OutcomeLines(odds, shown);
        for (int index = 0; index < lines; index++)
        {
            int i = shown[index];
            float top = OutcomesTop + (index * OutcomePitch);

            string word = GameText.Get(i == 1 ? "forge.chance.no_change" : i == 2 ? "forge.chance.downgrade" : "forge.chance.destroy");
            string share = _chances[i].Get((odds[i], language), static k => Share(k.Share));
            RectangleF row = GetNoteRect(frame.Forge.Ox, frame.Forge.Oy, top, OutcomePitch);
            float right = MathF.Floor(row.Right - Width(frame.Window.Font, share, UiMetrics.BodyScale));
            UiText.DrawTruncatedOutlinedString(
                frame.Window.SpriteBatch,
                frame.Window.Font,
                word,
                new Vector2(row.X, row.Y),
                right - row.X - UiMetrics.Space2,
                UiPalette.TextMuted,
                UiPalette.TextOutline,
                UiMetrics.BodyScale);
            frame.Window.SpriteBatch.DrawOutlinedString(frame.Window.Font, share, new Vector2(right, row.Y), i == 1 ? UiPalette.TextPrimary : i == 2 ? ForgeOutcomeStyle.Downgrade : UiPalette.DangerText, UiPalette.TextOutline, UiMetrics.BodyScale);
        }
    }

    private static float Width(BitmapFont font, string text, float scale) => font.MeasureString(text, TextLayoutOptions.Default, scale).Width;

    // A decimal only where there is one.
    private static string Share(int thousandths) => GameText.Numbers.Percent(thousandths / 10d, thousandths % 10 == 0 ? 0 : 1);
}
