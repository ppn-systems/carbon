// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Hud.Codex;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.PlayerTrade;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Targeting;

/// <summary>
/// The player target frame at the top left (ADR-059): the focused player's name, level and health with small action
/// icons (Trade, Whisper, Add friend and Invite to guild, ADR-060; an icon the player cannot use is drawn dimmed), and
/// a compact list of the other players targeted recently. Clicking the frame cycles the focus; clicking a list row focuses that player.
/// </summary>
internal static class PlayerTargetWidget
{
    /// <summary>Most players kept in the target list.</summary>
    public const int MaxTargets = 3;

    private const float X = 16f;
    private const float Y = 8f;
    private const float CardW = 232f;
    private const float CardH = 80f;
    private const float IconSize = 26f;
    private const float RowH = 22f;
    private const float NameScale = 0.9f;
    private const float TitleScale = 0.78f;
    private const float TitleGap = 6f;
    private const float Pad = 10f;
    private const float NameY = Y + 5f;
    private const float TitleBesideY = Y + 7f;
    private const float TitleBelowY = Y + 22f;
    private const float BarY = Y + 39f;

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
    public static RectangleF CardRect() => new(X, Y, CardW, CardH);

    /// <summary>Gets the focused player's health bar.</summary>
    public static RectangleF HealthRect() => new(X + Pad, BarY, CardW - (Pad * 2f), 6f);

    /// <summary>Gets action icon <paramref name="index"/> (see <see cref="Icons"/>).</summary>
    public static RectangleF IconRect(int index) => new(X + 10f + (index * (IconSize + 6f)), Y + CardH - IconSize - 8f, IconSize, IconSize);

    /// <summary>Gets the list row of the <paramref name="index"/>-th other target.</summary>
    public static RectangleF RowRect(int index) => new(X, Y + CardH + 4f + (index * (RowH + 3f)), CardW, RowH);

    /// <summary>Resolves the targeted players still in view, focused first.</summary>
    /// <param name="world">The world (remote entities).</param>
    /// <param name="targets">Targeted network ids, focused first.</param>
    /// <param name="resolved">Receives the views.</param>
    /// <returns>How many were resolved.</returns>
    public static int Resolve(IWorldReadModel world, IReadOnlyList<ulong> targets, Span<RemoteEntityView> resolved)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(targets);
        int count = 0;
        IReadOnlyList<RemoteEntityView> remotes = world.RemoteEntities;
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
    public static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, ReadOnlySpan<RemoteEntityView> targets, Vector2? mouse, int enabledMask = TradeOnly)
    {
        if (targets.IsEmpty)
        {
            return;
        }

        skin.DrawPanel(spriteBatch, UiPanelStyle.OrnateHighlight, CardRect(), UiPalette.WindowFill, UiPalette.BorderOuter);
        for (int i = 0; i < Icons.Length; i++)
        {
            RectangleF icon = IconRect(i);
            bool enabled = IsEnabled(enabledMask, i);
            bool hover = enabled && mouse.HasValue && icon.Contains(mouse.Value);
            skin.DrawButton(spriteBatch, in icon, hover ? UiPalette.SlotHoverFill : enabled ? UiPalette.CardFill : UiPalette.SlotFill, enabled ? UiPalette.BorderActive : UiPalette.BorderSubtle);
        }

        for (int i = 1; i < targets.Length; i++)
        {
            RectangleF row = RowRect(i - 1);
            skin.DrawInset(spriteBatch, in row, mouse.HasValue && row.Contains(mouse.Value) ? UiPalette.SlotHoverFill : UiPalette.SlotFill, UiPalette.BorderSubtle);
        }
    }

    /// <summary>Draws the health bars and icons.</summary>
    public static void DrawGeometry(GeometryBatch batch, ReadOnlySpan<RemoteEntityView> targets, int enabledMask = TradeOnly)
    {
        if (targets.IsEmpty)
        {
            return;
        }

        RemoteEntityView focus = targets[0];
        RectangleF bar = HealthRect();
        float ratio = Math.Clamp(focus.CurrentHealth / MathF.Max(1f, focus.MaxHealth), 0f, 1f);
        batch.FillRectangle(new RectangleF(bar.X - 1f, bar.Y - 1f, bar.Width + 2f, bar.Height + 2f), UiPalette.BarRim);
        batch.FillRectangle(bar, UiPalette.SlotFill);
        batch.FillRectangle(new RectangleF(bar.X, bar.Y, bar.Width * ratio, bar.Height), UiPalette.HpFill);

        for (int i = 0; i < Icons.Length; i++)
        {
            RectangleF icon = IconRect(i);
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
    /// <param name="scratch">Receives a title wider than the whole card, cut.</param>
    /// <param name="at">Where the returned text starts.</param>
    /// <returns>The text to draw.</returns>
    public static ReadOnlySpan<char> FitTitle(BitmapFont font, string name, string title, Span<char> scratch, out Vector2 at)
    {
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(title);
        float nameRight = X + Pad + font.MeasureString(name, TextLayoutOptions.Default, FitNameScale(font, name)).Width;
        float width = font.MeasureString(title, TextLayoutOptions.Default, TitleScale).Width;
        if (nameRight + TitleGap + width <= X + CardW - Pad)
        {
            at = new Vector2(X + CardW - Pad - width, TitleBesideY);
            return title;
        }

        at = new Vector2(X + Pad, TitleBelowY);
        return NineSliceUiSkin.TruncateToWidth(font, title.AsSpan(), CardW - (Pad * 2f), scratch, out _, TitleScale);
    }

    /// <summary>Draws the names and realm titles, and the hovered icon's label.</summary>
    public static void DrawText(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        BitmapFont font,
        ReadOnlySpan<RemoteEntityView> targets,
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
        spriteBatch.DrawOutlinedString(font, focus.Name, new Vector2(X + Pad, NameY), UiPalette.TextWarm, black, 1, FitNameScale(font, focus.Name));
        if (showRealmTitles)
        {
            Carbon.Progression.Config.PowerRealmTierConfig? realm = progression?.PowerRealms.Resolve(focus.Power);
            byte tier = realm?.Tier ?? 1;
            string realmName = titleId.Length > 0 ? AchievementText.Title(titleId) : GameText.PowerRealmName(realm?.Code ?? "forsaken_stray");
            Span<char> scratch = stackalloc char[64];
            ReadOnlySpan<char> fitted = FitTitle(font, focus.Name, realmName, scratch, out Vector2 titleAt);
            spriteBatch.DrawOutlinedString(font, fitted, titleAt, PowerRealmPalette.Accent(tier), black, 1, TitleScale);
        }
        for (int i = 1; i < targets.Length; i++)
        {
            RectangleF row = RowRect(i - 1);
            spriteBatch.DrawOutlinedString(font, targets[i].Name, new Vector2(row.X + 8f, row.Y + 3f), UiPalette.TextPrimary, black, 1, 0.8f);
        }

        // The icons speak for themselves; hovering one names it.
        for (int i = 0; mouse.HasValue && i < Icons.Length; i++)
        {
            RectangleF icon = IconRect(i);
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
            skin.DrawCard(spriteBatch, card, UiPalette.BorderOuter, bodyAlpha: 250);
            spriteBatch.DrawOutlinedString(font, label, new Vector2(card.X + 7f, card.Y + 4f), IsEnabled(enabledMask, i) ? UiPalette.TextWarm : UiPalette.TextMuted, black, 1, 0.85f);
        }
    }
}
