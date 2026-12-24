// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.PlayerTrade;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Desktop.Hud.Text;

namespace Carbon.Desktop.Hud.PlayerTrade;

/// <summary>
/// The small trade request notice (ADR-059), in a slot directly above the minimap: while it shows, the minimap/clock column
/// moves down by <see cref="ColumnInset"/> (the <c>columnInset</c> of the <see cref="HudColumnLayout"/> helpers). It holds a trade icon, the requester's
/// name (a marquee when it is too long), Accept and Decline buttons and a bar that runs down until the request expires.
/// No sentences: the icon says what it is.
/// </summary>
internal static class PlayerTradeInviteWidget
{
    /// <summary>Notice height.</summary>
    public const float Height = 34f;

    private const float ButtonSize = 24f;

    private static readonly ColorRgba s_gold = new(250, 204, 21, 255);
    private static readonly ColorRgba s_goldLight = new(254, 240, 138, 255);
    private static readonly ColorRgba s_timer = new(250, 204, 21, 220);

    /// <summary>Gets how far the column moves down while the notice shows: its height and the column gap.</summary>
    public const float ColumnInset = Height + HudColumnLayout.Gap;

    /// <summary>Gets the notice: the top of the right-hand column, directly above the minimap.</summary>
    public static RectangleF Rect(int viewportWidth) =>
        new(viewportWidth - HudColumnLayout.EdgeMargin - HudColumnLayout.ColumnWidth, HudColumnLayout.TopMargin, HudColumnLayout.ColumnWidth, Height);

    /// <summary>Gets the Accept button.</summary>
    public static RectangleF AcceptRect(int viewportWidth)
    {
        RectangleF r = Rect(viewportWidth);
        return new RectangleF(r.Right - (2f * ButtonSize) - 10f, r.Y + 5f, ButtonSize, ButtonSize);
    }

    /// <summary>Gets the Decline button.</summary>
    public static RectangleF DeclineRect(int viewportWidth)
    {
        RectangleF r = Rect(viewportWidth);
        return new RectangleF(r.Right - ButtonSize - 6f, r.Y + 5f, ButtonSize, ButtonSize);
    }

    /// <summary>Gets the name box between the icon and the buttons.</summary>
    public static RectangleF NameRect(int viewportWidth)
    {
        RectangleF r = Rect(viewportWidth);
        float left = r.X + 30f;
        return new RectangleF(left, r.Y + 7f, AcceptRect(viewportWidth).X - 6f - left, 20f);
    }

    /// <summary>Draws the frames.</summary>
    public static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, int viewportWidth, Vector2? mouse)
    {
        skin.DrawPanel(spriteBatch, UiPanelStyle.OrnateHighlight, Rect(viewportWidth), UiPalette.WindowFill, UiPalette.BorderActive);
        RectangleF accept = AcceptRect(viewportWidth);
        RectangleF decline = DeclineRect(viewportWidth);
        skin.DrawButton(spriteBatch, in accept, mouse.HasValue && accept.Contains(mouse.Value) ? UiPalette.ConfirmHoverFill : UiPalette.ConfirmFill, UiPalette.ConfirmBorder);
        skin.DrawButton(spriteBatch, in decline, mouse.HasValue && decline.Contains(mouse.Value) ? new ColorRgba(158, 46, 52, 245) : UiPalette.DangerFill, UiPalette.DangerBorder);
    }

    /// <summary>Draws the icons and the expiry bar.</summary>
    public static void DrawGeometry(GeometryBatch batch, int viewportWidth, PlayerTradeInviteView invite, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(invite);
        RectangleF r = Rect(viewportWidth);
        PlayerTradeGlyphs.Draw(batch, PlayerTradeGlyph.Trade, new RectangleF(r.X + 6f, r.Y + 6f, 22f, 22f), s_gold, s_goldLight);
        PlayerTradeGlyphs.Draw(batch, PlayerTradeGlyph.Check, AcceptRect(viewportWidth), UiPalette.TextPrimary, UiPalette.TextPrimary);
        PlayerTradeGlyphs.Draw(batch, PlayerTradeGlyph.Cross, DeclineRect(viewportWidth), UiPalette.TextPrimary, UiPalette.TextPrimary);
        double total = Math.Max(0.001d, (invite.ExpiresAt - invite.ReceivedAt).TotalSeconds);
        float share = (float)Math.Clamp((invite.ExpiresAt - now).TotalSeconds / total, 0d, 1d);
        batch.FillRectangle(new RectangleF(r.X + 4f, r.Bottom - 4f, (r.Width - 8f) * share, 2f), s_timer);
    }

    /// <summary>Draws the requester's name, scrolling when it does not fit.</summary>
    public static void DrawText(SpriteBatch spriteBatch, BitmapFont font, int viewportWidth, PlayerTradeInviteView invite, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(invite);
        RectangleF box = NameRect(viewportWidth);
        string name = invite.RequesterName;
        float full = font.MeasureString(name, TextLayoutOptions.Default).Width;
        int fits = name.Length;
        if (full > box.Width && name.Length > 0)
        {
            fits = Math.Max(1, (int)MathF.Floor(name.Length * (box.Width / full)) - 1);
        }

        (int start, int length) = MarqueeText.Window(name, fits, (float)(now - invite.ReceivedAt).TotalSeconds);
        spriteBatch.DrawOutlinedString(font, name.AsSpan(start, length), new Vector2(box.X, box.Y), UiPalette.TextWarm, UiPalette.TextOutline, 1, 0.9f);
    }
}
