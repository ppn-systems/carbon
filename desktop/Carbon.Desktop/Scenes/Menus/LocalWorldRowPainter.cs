// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Contracts.Common.Sidecar;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Menu.Browsing.Worlds;
using Carbon.Desktop.Ui.Menu;
using Carbon.Desktop.Ui.Menu.Widgets.Emblems;
using Carbon.Desktop.Ui.Skin;
using Carbon.Economy.Rules;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Scenes.Menus;

/// <summary>
/// What a world's row shows over the shared row: the seed emblem, the name, when it was played, its mode and seed, and
/// the play mark. The texts of a slot are built once per world and language.
/// </summary>
internal sealed class LocalWorldRowPainter(int slots)
{
    private static readonly ColorRgba s_modePillFill = new(22, 54, 44, 220);
    private static readonly ColorRgba s_modePillBorder = new(82, 152, 118, 195);
    private static readonly ColorRgba s_modePillText = new(166, 234, 194, 255);
    private static readonly ColorRgba s_playRestFill = new(28, 36, 52, 175);
    private static readonly ColorRgba s_playSelectedFill = new(38, 92, 66, 235);
    private static readonly ColorRgba s_timestampText = new(170, 184, 206, 235);
    private static readonly ColorRgba s_seedText = new(138, 152, 176, 220);
    private static readonly ColorRgba s_titleShadow = new(4, 6, 12, 195);
    private static readonly ColorRgba s_rulesPillFill = new(62, 46, 18, 220);
    private static readonly ColorRgba s_rulesPillBorder = new(178, 136, 62, 195);
    private static readonly ColorRgba s_rulesPillText = new(246, 214, 146, 255);

    private static readonly ColorRgba s_endedPillFill = new(44, 34, 74, 225);
    private static readonly ColorRgba s_endedPillBorder = new(154, 134, 214, 205);
    private static readonly ColorRgba s_endedPillText = new(226, 218, 255, 255);

    private readonly RowTexts[] _texts = new RowTexts[slots];

    /// <summary>Gets where the picture of a row's world stands.</summary>
    public static RectangleF Thumbnail(in RectangleF row) => new(row.X + 14f, row.Y + 9f, 56f, 56f);

    /// <summary>
    /// Draws the emblem, the mode pill and the play mark of the row in <paramref name="b"/>. With the picture of its land
    /// already drawn (<paramref name="pictured"/>), only the rim goes round it.
    /// </summary>
    public void DrawGeometry(
        GeometryBatch geometry, BitmapFont captionFont, int slot, LocalWorldEntry world, in RectangleF b, bool selected, bool hovered, bool pictured)
    {
        ref RowTexts cache = ref this.Texts(slot, world);
        float hot = hovered ? 1f : 0f;
        RectangleF thumb = Thumbnail(in b);
        if (pictured)
        {
            geometry.DrawRectangle(new RectangleF(thumb.X - 0.5f, thumb.Y - 0.5f, thumb.Width + 1f, thumb.Height + 1f), UiPalette.BarRim, 1f);
            geometry.DrawRectangle(
                new RectangleF(thumb.X - 2f, thumb.Y - 2f, thumb.Width + 4f, thumb.Height + 4f),
                selected ? UiPalette.BorderActive : UiPalette.BorderOuter,
                1.5f);
        }
        else
        {
            MenuEmblems.DrawWorldEmblem(geometry, in thumb, world.Seed, selected);
        }

        float textX = b.X + 82f;
        float modeW = captionFont.MeasureString(cache.ModeText, TextLayoutOptions.Default, 1f).Width;
        float pillW = MathF.Min(modeW + 14f, b.Width - 150f);
        RectangleF modePill = new(textX, b.Y + 33f, pillW, 18f);
        bool ended = world.End is not null;
        geometry.FillRectangle(in modePill, ended ? s_endedPillFill : s_modePillFill);
        geometry.DrawRectangle(in modePill, ended ? s_endedPillBorder : s_modePillBorder, 1f);

        float rulesW = RulesPillWidth(captionFont, cache.RulesText, in b, pillW);
        if (rulesW > 0f)
        {
            RectangleF rulesPill = new(modePill.Right + 8f, b.Y + 33f, rulesW, 18f);
            geometry.FillRectangle(in rulesPill, s_rulesPillFill);
            geometry.DrawRectangle(in rulesPill, s_rulesPillBorder, 1f);
        }

        Vector2 playCenter = new(b.Right - 28f, b.Y + (b.Height * 0.5f));
        ColorRgba playFill = selected ? s_playSelectedFill : s_playRestFill;
        ColorRgba playRing = selected ? UiPalette.ConfirmBorder : MenuPalette.MixRounded(UiPalette.BorderSubtle, UiPalette.BorderOuter, hot);
        ColorRgba arrowColor = selected ? UiPalette.TextPrimary : MenuPalette.MixRounded(UiPalette.TextMuted, UiPalette.TextPrimary, hot);
        geometry.FillCircle(playCenter, 14f, playFill, segments: 20);
        geometry.DrawCircle(playCenter, 14f, playRing, segments: 20, thickness: 1.5f);
        geometry.FillTriangle(
            playCenter + new Vector2(-4f, -5.5f),
            playCenter + new Vector2(6f, 0f),
            playCenter + new Vector2(-4f, 5.5f),
            arrowColor);
    }

    /// <summary>Draws the texts of the row in <paramref name="b"/>.</summary>
    public void DrawTexts(
        SpriteBatch spriteBatch, BitmapFont titleFont, BitmapFont captionFont, int slot, LocalWorldEntry world, in RectangleF b, bool selected)
    {
        float textX = b.X + 82f;
        float rightEdge = b.Right - 54f;
        ref RowTexts cache = ref this.Texts(slot, world);

        float playedW = captionFont.MeasureString(cache.PlayedText, TextLayoutOptions.Default, 1f).Width;
        float playedX = MathF.Max(textX + 90f, rightEdge - playedW);
        spriteBatch.DrawString(captionFont, cache.PlayedText, new Vector2(playedX, b.Y + 11f), TextLayoutOptions.Default, s_timestampText, 1f);

        float titleMaxW = MathF.Max(40f, playedX - textX - 12f);
        DrawTruncatedCleanString(spriteBatch, titleFont, world.Name, new Vector2(textX, b.Y + 9f), titleMaxW, selected ? UiPalette.TextWarm : UiPalette.TextPrimary, s_titleShadow);

        float modeW = captionFont.MeasureString(cache.ModeText, TextLayoutOptions.Default, 1f).Width;
        float pillW = MathF.Min(modeW + 14f, b.Width - 150f);
        DrawTruncatedCleanString(spriteBatch, captionFont, cache.ModeText, new Vector2(textX + 7f, b.Y + 35f), pillW - 14f, world.End is null ? s_modePillText : s_endedPillText);

        float rulesW = RulesPillWidth(captionFont, cache.RulesText, in b, pillW);
        if (rulesW > 0f)
        {
            DrawTruncatedCleanString(spriteBatch, captionFont, cache.RulesText, new Vector2(textX + pillW + 15f, b.Y + 35f), rulesW - 14f, s_rulesPillText);
        }

        DrawTruncatedCleanString(spriteBatch, captionFont, cache.SeedLine, new Vector2(textX, b.Y + 54f), rightEdge - textX, s_seedText);
    }

    private ref RowTexts Texts(int slot, LocalWorldEntry world)
    {
        int localeVersion = GameText.Current.Version;
        ref RowTexts cache = ref _texts[slot];
        if (!string.Equals(cache.WorldId, world.Id, StringComparison.Ordinal) ||
            cache.LastPlayedUtc != world.LastPlayedUtc ||
            cache.Seed != world.Seed ||
            cache.DefaultGameMode != world.DefaultGameMode ||
            cache.Rules != world.Rules ||
            cache.End != world.End ||
            cache.LocaleVersion != localeVersion)
        {
            cache.WorldId = world.Id;
            cache.LastPlayedUtc = world.LastPlayedUtc;
            cache.Seed = world.Seed;
            cache.DefaultGameMode = world.DefaultGameMode;
            cache.Rules = world.Rules;
            cache.RulesText = WorldRuleWords.Differences(world.Rules);
            cache.LocaleVersion = localeVersion;
            cache.PlayedText = DurationTextFormatter.DayAndTime(world.LastPlayedUtc.ToLocalTime());
            cache.End = world.End;
            cache.ModeText = DescribeMode(world);
            cache.SeedLine = GameText.Format("singleplayer.seed_line", new TextArg("seed", world.Seed.ToString(CultureInfo.InvariantCulture)));
        }

        return ref cache;
    }

    // A world whose life ended says so where its mode stood, with the day and the realm reached (ADR-202 D12).
    private static string DescribeMode(LocalWorldEntry world) => world.End is { } end
        ? GameText.Format("singleplayer.ended_line", new TextArg("day", end.Day), new TextArg("realm", GameText.PowerRealmName(end.RealmCode)))
        : GameText.Get(world.DefaultGameMode == GameMode.Creative ? "singleplayer.mode_creative" : "singleplayer.mode_survival");

    // What differs from the standard rules, as far as the row has room beside the mode; none for a standard world.
    private static float RulesPillWidth(BitmapFont captionFont, string text, in RectangleF row, float modeWidth) =>
        text.Length == 0
            ? 0f
            : MathF.Min(captionFont.MeasureString(text, TextLayoutOptions.Default, 1f).Width + 14f, row.Width - 150f - modeWidth);

    private static void DrawTruncatedCleanString(
        SpriteBatch spriteBatch,
        BitmapFont font,
        ReadOnlySpan<char> text,
        Vector2 position,
        float maxWidth,
        ColorRgba color,
        ColorRgba? dropShadow = null)
    {
        if (text.IsEmpty || maxWidth <= 8f)
        {
            return;
        }

        int capacity = text.Length + 2;
        char[]? rented = null;
        Span<char> scratch = capacity <= 256
            ? stackalloc char[256]
            : (rented = System.Buffers.ArrayPool<char>.Shared.Rent(capacity));
        try
        {
            ReadOnlySpan<char> fitted = UiText.TruncateToWidth(font, text, maxWidth, scratch, out _, 1f);
            if (fitted.IsEmpty)
            {
                return;
            }

            if (dropShadow is { } shadow)
            {
                spriteBatch.DrawString(font, fitted, position + Vector2.One, TextLayoutOptions.Default, shadow, 1f);
            }

            spriteBatch.DrawString(font, fitted, position, TextLayoutOptions.Default, color, 1f);
        }
        finally
        {
            if (rented is not null)
            {
                System.Buffers.ArrayPool<char>.Shared.Return(rented);
            }
        }
    }

    private struct RowTexts
    {
        public string? WorldId;
        public DateTimeOffset LastPlayedUtc;
        public ulong Seed;
        public GameMode DefaultGameMode;
        public WorldRules? Rules;
        public LocalWorldEnd? End;
        public string RulesText;
        public int LocaleVersion;
        public string PlayedText;
        public string ModeText;
        public string SeedLine;
    }
}
