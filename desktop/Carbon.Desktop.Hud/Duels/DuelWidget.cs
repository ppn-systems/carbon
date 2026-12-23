// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Duels;
using Carbon.Desktop.Hud.PlayerTrade;
using Carbon.Desktop.Hud.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Duels;

/// <summary>
/// The duel notice (ADR-084), the trade request notice's twin in the slot above the minimap: the opponent, the clock and
/// the buttons that fit the moment (accept and decline, withdraw, forfeit), with a bar that runs down. The countdown is
/// also drawn large in the middle of the screen, and a player outside the ring sees how long they have to get back.
/// </summary>
internal static class DuelWidget
{
    /// <summary>Notice height.</summary>
    public const float Height = PlayerTradeInviteWidget.Height;

    /// <summary>How far the column moves down while the notice shows.</summary>
    public const float ColumnInset = PlayerTradeInviteWidget.ColumnInset;

    private const float ButtonSize = 24f;

    private static readonly ColorRgba s_gold = new(250, 204, 21, 255);
    private static readonly ColorRgba s_goldLight = new(254, 240, 138, 255);
    private static readonly ColorRgba s_warning = new(239, 68, 68, 255);

    // Clock texts by second, built once each: the frame path does not allocate in steady state.
    private static readonly string?[] s_clock = new string?[601];

    /// <summary>Gets the notice, <paramref name="top"/> below the top of the right-hand column.</summary>
    public static RectangleF Rect(int viewportWidth, float top) =>
        new(viewportWidth - HudLayout.EdgeMargin - HudLayout.ColumnWidth, HudLayout.TopMargin + top, HudLayout.ColumnWidth, Height);

    /// <summary>Gets the right button: decline, withdraw or forfeit.</summary>
    public static RectangleF CancelRect(int viewportWidth, float top)
    {
        RectangleF r = Rect(viewportWidth, top);
        return new RectangleF(r.Right - ButtonSize - 6f, r.Y + 5f, ButtonSize, ButtonSize);
    }

    /// <summary>Gets the Accept button (incoming invitation only).</summary>
    public static RectangleF AcceptRect(int viewportWidth, float top)
    {
        RectangleF r = Rect(viewportWidth, top);
        return new RectangleF(r.Right - (2f * ButtonSize) - 10f, r.Y + 5f, ButtonSize, ButtonSize);
    }

    /// <summary>Gets whether the notice has an Accept button.</summary>
    public static bool CanAccept(DuelView duel)
    {
        ArgumentNullException.ThrowIfNull(duel);
        return duel is { Phase: DuelPhase.Invited, Incoming: true };
    }

    /// <summary>Gets <paramref name="time"/> as <c>m:ss</c>, rounded up.</summary>
    public static string Clock(TimeSpan time)
    {
        int seconds = Math.Clamp((int)Math.Ceiling(time.TotalSeconds), 0, s_clock.Length - 1);
        return s_clock[seconds] ??= string.Create(CultureInfo.InvariantCulture, $"{seconds / 60}:{seconds % 60:00}");
    }

    /// <summary>Draws the frames.</summary>
    public static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, int viewportWidth, float top, DuelView duel, Vector2? mouse)
    {
        ArgumentNullException.ThrowIfNull(duel);
        skin.DrawPanel(spriteBatch, UiPanelStyle.OrnateHighlight, Rect(viewportWidth, top), UiPalette.WindowFill, UiPalette.BorderActive);
        if (CanAccept(duel))
        {
            RectangleF accept = AcceptRect(viewportWidth, top);
            skin.DrawButton(spriteBatch, in accept, mouse.HasValue && accept.Contains(mouse.Value) ? UiPalette.ConfirmHoverFill : UiPalette.ConfirmFill, UiPalette.ConfirmBorder);
        }

        RectangleF cancel = CancelRect(viewportWidth, top);
        skin.DrawButton(spriteBatch, in cancel, mouse.HasValue && cancel.Contains(mouse.Value) ? new ColorRgba(158, 46, 52, 245) : UiPalette.DangerFill, UiPalette.DangerBorder);
    }

    /// <summary>Draws the icons and the bar.</summary>
    public static void DrawGeometry(GeometryBatch batch, int viewportWidth, float top, DuelView duel, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(duel);
        RectangleF r = Rect(viewportWidth, top);
        PlayerTradeGlyphs.Draw(batch, PlayerTradeGlyph.Duel, new RectangleF(r.X + 6f, r.Y + 6f, 22f, 22f), s_gold, s_goldLight);
        if (CanAccept(duel))
        {
            PlayerTradeGlyphs.Draw(batch, PlayerTradeGlyph.Check, AcceptRect(viewportWidth, top), UiPalette.TextPrimary, UiPalette.TextPrimary);
        }

        PlayerTradeGlyphs.Draw(batch, PlayerTradeGlyph.Cross, CancelRect(viewportWidth, top), UiPalette.TextPrimary, UiPalette.TextPrimary);
        double total = Math.Max(0.001d, (duel.EndsAt - duel.ReceivedAt).TotalSeconds);
        float share = (float)Math.Clamp((duel.EndsAt - now).TotalSeconds / total, 0d, 1d);
        batch.FillRectangle(new RectangleF(r.X + 4f, r.Bottom - 4f, (r.Width - 8f) * share, 2f), duel.ReturnBy is null ? s_gold : s_warning);
    }

    /// <summary>Draws the name (or the way back), the clock, the countdown and the hovered button's label.</summary>
    public static void DrawText(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        BitmapFont font,
        int viewportWidth,
        int viewportHeight,
        float top,
        DuelView duel,
        DateTimeOffset now,
        Vector2? mouse)
    {
        ArgumentNullException.ThrowIfNull(duel);
        ColorRgba outline = UiPalette.TextOutline;
        RectangleF r = Rect(viewportWidth, top);
        RectangleF cancel = CancelRect(viewportWidth, top);
        float right = (CanAccept(duel) ? AcceptRect(viewportWidth, top).X : cancel.X) - 6f;

        // The server only says how long is left when something changes or once a second; this counts in between.
        string clock = Clock(duel.EndsAt - now);
        float clockWidth = font.MeasureString(clock, TextLayoutOptions.Default).Width * 0.9f;
        spriteBatch.DrawOutlinedString(font, clock, new Vector2(right - clockWidth, r.Y + 7f), UiPalette.TextPrimary, outline, 1, 0.9f);

        float left = r.X + 30f;
        float room = right - clockWidth - 6f - left;
        bool outside = duel.ReturnBy is not null;
        string label = outside ? GameText.Get("duel.return") : duel.OpponentName;
        float full = font.MeasureString(label, TextLayoutOptions.Default).Width * 0.9f;
        int fits = full > room && label.Length > 0 ? Math.Max(1, (int)MathF.Floor(label.Length * (room / full)) - 1) : label.Length;
        (int start, int length) = MarqueeText.Window(label, fits, (float)(now - duel.ReceivedAt).TotalSeconds);
        spriteBatch.DrawOutlinedString(font, label.AsSpan(start, length), new Vector2(left, r.Y + 7f), outside ? s_warning : UiPalette.TextWarm, outline, 1, 0.9f);

        if (duel.ReturnBy is { } returnBy)
        {
            DrawCentred(spriteBatch, font, GameText.Get("duel.return"), viewportWidth, viewportHeight * 0.24f, s_warning, 1.4f);
            DrawCentred(spriteBatch, font, Clock(returnBy - now), viewportWidth, (viewportHeight * 0.24f) + 26f, s_warning, 2.4f);
        }
        else if (duel.Phase == DuelPhase.Countdown)
        {
            DrawCentred(spriteBatch, font, Clock(duel.EndsAt - now), viewportWidth, viewportHeight * 0.26f, s_goldLight, 3f);
        }

        // The icons speak for themselves; hovering one names it.
        if (mouse is not { } at)
        {
            return;
        }

        bool overAccept = CanAccept(duel) && AcceptRect(viewportWidth, top).Contains(at);
        if (!overAccept && !cancel.Contains(at))
        {
            return;
        }

        string hint = GameText.Get(overAccept ? "duel.accept" : duel.Phase == DuelPhase.Invited ? "duel.decline" : "duel.forfeit");
        TextMeasureOutcome size = font.MeasureString(hint, TextLayoutOptions.Default);
        float width = MathF.Ceiling(size.Width * 0.85f) + 14f;
        RectangleF card = new(MathF.Min(cancel.X, r.Right - width), r.Bottom + 4f, width, MathF.Ceiling(size.Height * 0.85f) + 8f);
        skin.DrawCard(spriteBatch, card, UiPalette.BorderOuter, bodyAlpha: 250);
        spriteBatch.DrawOutlinedString(font, hint, new Vector2(card.X + 7f, card.Y + 4f), UiPalette.TextWarm, outline, 1, 0.85f);
    }

    private static void DrawCentred(SpriteBatch spriteBatch, BitmapFont font, string text, int viewportWidth, float y, ColorRgba color, float scale)
    {
        float width = font.MeasureString(text, TextLayoutOptions.Default).Width * scale;
        spriteBatch.DrawOutlinedString(font, text, new Vector2(MathF.Floor((viewportWidth - width) * 0.5f), y), color, UiPalette.TextOutline, 1, scale);
    }
}
