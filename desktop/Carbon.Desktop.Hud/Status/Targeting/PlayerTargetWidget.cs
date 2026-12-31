// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Codex;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Economy.PlayerTrade;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Status.Targeting;

/// <summary>
/// The player target frame at the top left (ADR-059): the focused player's name, level and health with small action
/// icons (Trade, Whisper, Add friend and Invite to guild, ADR-060; an icon the player cannot use is drawn dimmed), and
/// a compact list of the other players targeted recently. Clicking the frame cycles the focus; clicking a list row focuses that player.
/// </summary>
internal static class PlayerTargetWidget
{
    /// <summary>Most players kept in the target list.</summary>
    public const int MaxTargets = 3;

    private const float X = HudColumnLayout.EdgeMargin;
    private const float CardW = HudColumnLayout.ColumnWidth;
    private const float CardH = 83f;
    private const float IconSize = 26f;
    private const float RowH = 22f;
    private const float NameScale = 0.9f;
    private const float TitleScale = 0.78f;
    private const float TitleGap = 6f;
    private const float Pad = 10f;
    private const float NameY = 5f;
    private const float TitleBesideY = 7f;
    private const float TitleBelowY = 22f;
    private const float BarHeight = 6f;
    private const float BarToButtons = 4f;

    /// <summary>The bar ends <see cref="BarToButtons"/> above the buttons.</summary>
    private const float BarY = CardH - IconSize - IconBottom - BarToButtons - BarHeight;
    private const float IconBottom = 8f;

    private static readonly ColorRgba s_gold = new(250, 204, 21, 255);
    private static readonly ColorRgba s_goldLight = new(254, 240, 138, 255);
    private static readonly ColorRgba s_disabled = new(84, 94, 112, 255);

    /// <summary>The enabled icons when only trading is known: bit <c>i</c> is <see cref="Icons"/>[i].</summary>
    public const int TradeOnly = 1 | (1 << DuelIcon);

    /// <summary>The duel icon's index in <see cref="Icons"/>.</summary>
    public const int DuelIcon = 4;

    /// <summary>The party invite icon's index in <see cref="Icons"/>.</summary>
    public const int PartyIcon = 5;

    /// <summary>Gets whether icon <paramref name="index"/> is enabled in <paramref name="enabledMask"/>.</summary>
    /// <param name="enabledMask">Bit <c>i</c> enables <see cref="Icons"/>[i].</param>
    /// <param name="index">The icon.</param>
    /// <returns><see langword="true"/> when enabled.</returns>
    public static bool IsEnabled(int enabledMask, int index) => (enabledMask & (1 << index)) != 0;

    /// <summary>The icons of the frame, left to right.</summary>
    public static ReadOnlySpan<PlayerTradeGlyph> Icons => [PlayerTradeGlyph.Trade, PlayerTradeGlyph.Whisper, PlayerTradeGlyph.Friend, PlayerTradeGlyph.Guild, PlayerTradeGlyph.Duel, PlayerTradeGlyph.Party];

    /// <summary>Gets the focused player's card.</summary>
    public static RectangleF CardRect(float top) => new(X, top, CardW, CardH);

    /// <summary>Gets the focused player's health bar.</summary>
    public static RectangleF HealthRect(float top) => new(X + Pad, top + BarY, CardW - (Pad * 2f), BarHeight);

    /// <summary>Gets action icon <paramref name="index"/> (see <see cref="Icons"/>).</summary>
    public static RectangleF IconRect(int index, float top) => new(X + 10f + (index * (IconSize + 6f)), top + CardH - IconSize - IconBottom, IconSize, IconSize);

    /// <summary>Gets the list row of the <paramref name="index"/>-th other target.</summary>
    public static RectangleF RowRect(int index, float top) => new(X, top + CardH + 4f + (index * (RowH + 3f)), CardW, RowH);

    /// <summary>Gets how tall the card and the rows of <paramref name="count"/> targets are.</summary>
    public static float HeightOf(int count) => count <= 1 ? CardH : RowRect(count - 2, 0f).Bottom;

    /// <summary>Resolves the targeted players still in view, focused first.</summary>
    /// <param name="terrain">Who stands on the land.</param>
    /// <param name="targets">Targeted network ids, focused first.</param>
    /// <param name="resolved">Receives the views.</param>
    /// <returns>How many were resolved.</returns>
    public static int Resolve(IWorldTerrainView terrain, IReadOnlyList<ulong> targets, Span<RemoteEntityView> resolved)
    {
        ArgumentNullException.ThrowIfNull(terrain);
        ArgumentNullException.ThrowIfNull(targets);
        int count = 0;
        IReadOnlyList<RemoteEntityView> remotes = terrain.RemoteEntities;
        for (int t = 0; t < targets.Count && count < resolved.Length; t++)
        {
            for (int i = 0; i < remotes.Count; i++)
            {
                if (remotes[i].NetworkId == targets[t] && remotes[i].Kind == EntityKind.Player)
                {
                    resolved[count++] = remotes[i];
                    break;
                }
            }
        }

        return count;
    }

    /// <summary>Draws the frames.</summary>
    public static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, ReadOnlySpan<RemoteEntityView> targets, float top, Vector2? mouse, int enabledMask = TradeOnly)
    {
        if (targets.IsEmpty)
        {
            return;
        }

        RectangleF card = CardRect(top);
        HudPlate.Draw(spriteBatch, skin, in card);
        for (int i = 0; i < Icons.Length; i++)
        {
            RectangleF icon = IconRect(i, top);
            bool enabled = IsEnabled(enabledMask, i);
            bool hover = enabled && mouse.HasValue && icon.Contains(mouse.Value);
            skin.DrawButton(spriteBatch, in icon, hover ? UiPalette.SlotHoverFill : enabled ? UiPalette.CardFill : UiPalette.SlotFill, enabled ? UiPalette.BorderActive : UiPalette.BorderSubtle);
        }

        for (int i = 1; i < targets.Length; i++)
        {
            RectangleF row = RowRect(i - 1, top);
            HudPlate.Draw(spriteBatch, skin, in row);
            if (mouse.HasValue && row.Contains(mouse.Value))
            {
                skin.DrawFill(spriteBatch, in row, UiPalette.Hairline);
            }
        }
    }

    /// <summary>Draws the health bars and icons.</summary>
    public static void DrawGeometry(GeometryBatch batch, ReadOnlySpan<RemoteEntityView> targets, float top, int enabledMask = TradeOnly)
    {
        if (targets.IsEmpty)
        {
            return;
        }

        RemoteEntityView focus = targets[0];
        RectangleF bar = HealthRect(top);
        float ratio = Math.Clamp(focus.CurrentHealth / MathF.Max(1f, focus.MaxHealth), 0f, 1f);
        batch.FillRectangle(new RectangleF(bar.X - 1f, bar.Y - 1f, bar.Width + 2f, bar.Height + 2f), UiPalette.BarRim);
        batch.FillRectangle(bar, UiPalette.SlotFill);
        batch.FillRectangle(new RectangleF(bar.X, bar.Y, bar.Width * ratio, bar.Height), UiPalette.HpFill);

        for (int i = 0; i < Icons.Length; i++)
        {
            RectangleF icon = IconRect(i, top);
            if (IsEnabled(enabledMask, i))
            {
                PlayerTradeGlyphs.Draw(batch, Icons[i], icon, s_gold, s_goldLight);
            }
            else
            {
                PlayerTradeGlyphs.Draw(batch, Icons[i], icon, s_disabled, s_disabled);
            }
        }
    }

    /// <summary>Gets the name's scale: smaller only when the whole name is wider than the card, since it is never cut.</summary>
    /// <param name="font">The frame's font.</param>
    /// <param name="name">The focused player's name.</param>
    /// <returns>The scale to draw the name at.</returns>
    public static float FitNameScale(BitmapFont font, string name)
    {
        ArgumentNullException.ThrowIfNull(font);
        float width = font.MeasureString(name, TextLayoutOptions.Default, NameScale).Width;
        return width <= CardW - (Pad * 2f) ? NameScale : NameScale * (CardW - (Pad * 2f)) / width;
    }

    /// <summary>
    /// Places the title: at the right of the name when all of it fits there, else on its own line under the name, so
    /// neither has to be cut for the other (ADR-108).
    /// </summary>
    /// <param name="font">The frame's font.</param>
    /// <param name="name">The focused player's name.</param>
    /// <param name="title">The title or realm name to show.</param>
    /// <param name="top">Top of the card.</param>
    /// <param name="scratch">Receives a title wider than the whole card, cut.</param>
    /// <param name="at">Where the returned text starts.</param>
    /// <returns>The text to draw.</returns>
    public static ReadOnlySpan<char> FitTitle(BitmapFont font, string name, string title, float top, Span<char> scratch, out Vector2 at)
    {
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(title);
        float nameRight = X + Pad + font.MeasureString(name, TextLayoutOptions.Default, FitNameScale(font, name)).Width;
        float width = font.MeasureString(title, TextLayoutOptions.Default, TitleScale).Width;
        if (nameRight + TitleGap + width <= X + CardW - Pad)
        {
            at = new Vector2(X + CardW - Pad - width, top + TitleBesideY);
            return title;
        }

        at = new Vector2(X + Pad, top + TitleBelowY);
        return UiText.TruncateToWidth(font, title.AsSpan(), CardW - (Pad * 2f), scratch, out _, TitleScale);
    }

    /// <summary>Draws the names and realm titles, and the hovered icon's label.</summary>
    public static void DrawText(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        BitmapFont font,
        ReadOnlySpan<RemoteEntityView> targets,
        float top,
        Vector2? mouse,
        int enabledMask = TradeOnly,
        Carbon.Progression.Config.ProgressionConfig? progression = null,
        bool showRealmTitles = true,
        string titleId = "")
    {
        if (targets.IsEmpty)
        {
            return;
        }

        ColorRgba black = UiPalette.TextOutline;
        RemoteEntityView focus = targets[0];
        spriteBatch.DrawOutlinedString(font, focus.Name, new Vector2(X + Pad, top + NameY), UiPalette.TextWarm, black, FitNameScale(font, focus.Name));
        if (showRealmTitles)
        {
            Carbon.Progression.Config.PowerRealmTierConfig? realm = progression?.PowerRealms.Resolve(focus.Power);
            byte tier = realm?.Tier ?? 1;
            string realmName = titleId.Length > 0 ? AchievementText.Title(titleId) : GameText.PowerRealmName(realm?.Code ?? "forsaken_stray");
            Span<char> scratch = stackalloc char[64];
            ReadOnlySpan<char> fitted = FitTitle(font, focus.Name, realmName, top, scratch, out Vector2 titleAt);
            spriteBatch.DrawOutlinedString(font, fitted, titleAt, PowerRealmPalette.Accent(tier), black, TitleScale);
        }
        for (int i = 1; i < targets.Length; i++)
        {
            RectangleF row = RowRect(i - 1, top);
            spriteBatch.DrawOutlinedString(font, targets[i].Name, new Vector2(row.X + 8f, row.Y + 3f), UiPalette.TextPrimary, black, 0.8f);
        }

        // The icons speak for themselves; hovering one names it.
        for (int i = 0; mouse.HasValue && i < Icons.Length; i++)
        {
            RectangleF icon = IconRect(i, top);
            if (!icon.Contains(mouse.Value))
            {
                continue;
            }

            string label = GameText.Get(i switch
            {
                0 => "player_trade.icon.trade",
                1 => "player_trade.icon.whisper",
                2 => "player_trade.icon.friend",
                3 => "player_trade.icon.guild",
                4 => "duel.icon",
                _ => "party.icon",
            });
            TextMeasureOutcome size = font.MeasureString(label, TextLayoutOptions.Default);
            RectangleF card = new(icon.X, icon.Bottom + 4f, MathF.Ceiling(size.Width * 0.85f) + 14f, MathF.Ceiling(size.Height * 0.85f) + 8f);
            HudPlate.Draw(spriteBatch, skin, in card);
            spriteBatch.DrawOutlinedString(font, label, new Vector2(card.X + 7f, card.Y + 4f), IsEnabled(enabledMask, i) ? UiPalette.TextWarm : UiPalette.TextMuted, black, 0.85f);
        }
    }
}
