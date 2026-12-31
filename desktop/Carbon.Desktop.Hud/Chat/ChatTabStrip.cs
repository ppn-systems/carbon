// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Chat.Messages;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Chat;

/// <summary>The chat panel's tab row: labels, the active tab's accent, unread pills and the open offer mark.</summary>
internal sealed class ChatTabStrip
{
    private const float TabScale = 0.8f;
    private const float BadgeHeight = 12f;

    private static readonly ColorRgba s_tabActiveFill = new(28, 36, 52, 215);
    private static readonly ColorRgba s_tabHoverFill = new(255, 255, 255, 20);

    private readonly ChatPanelState _state;

    internal ChatTabStrip(ChatPanelState state) => _state = state;

    /// <summary>Draws the fill and accent of the active tab and the wash of the hovered one.</summary>
    internal void DrawHighlights(GeometryBatch batch, in RectangleF panel, Vector2? hoverMouse, float act)
    {
        for (int t = 0; t < ChatTabs.Count; t++)
        {
            ChatTab tab = (ChatTab)t;
            RectangleF rect = ChatPanelLayout.GetTabRect(in panel, tab);
            bool active = tab == _state.View.Tab;
            bool hovered = !active && hoverMouse is Vector2 m && rect.Contains(m);
            if (active)
            {
                batch.FillRectangle(in rect, ChatLogPainter.Fade(s_tabActiveFill, act));
                ColorRgba accent = TabAccentColor(tab);
                batch.FillRectangle(new RectangleF(rect.X + 2f, rect.Bottom - 2f, MathF.Max(0f, rect.Width - 4f), 2f), ChatLogPainter.Fade(accent, act));
            }
            else if (hovered)
            {
                batch.FillRectangle(in rect, ChatLogPainter.Fade(s_tabHoverFill, act));
            }
        }
    }

    private const string OfferMark = "!";

    /// <summary>Gets the mark that stays while an offer is open: a small pill over the All tab's top-right corner.</summary>
    internal static RectangleF GetOfferMarkRect(in RectangleF panel) =>
        GetBadgeRect(ChatPanelLayout.GetTabRect(in panel, ChatTab.All), 0f);

    internal void DrawText(SpriteBatch spriteBatch, BitmapFont font, BitmapFont captionFont, in RectangleF panel, float act)
    {
        ColorRgba outline = ChatLogPainter.Fade(UiPalette.TextOutline, act);
        byte captionMask = 0;

        for (int t = 0; t < ChatTabs.Count; t++)
        {
            ChatTab tab = (ChatTab)t;
            RectangleF rect = ChatPanelLayout.GetTabRect(in panel, tab);
            bool muted = tab == ChatTab.Guild && !_state.InGuild;
            ColorRgba color = tab == _state.View.Tab ? UiPalette.TextWarm : muted ? UiPalette.TextMuted : UiPalette.TextPrimary;
            string full = ChatLineFormatter.TabLabel(tab);
            TextMeasureOutcome m = font.MeasureString(full, TextLayoutOptions.Default, TabScale);
            if (m.Width <= rect.Width - 4f)
            {
                float tx = MathF.Floor(rect.X + ((rect.Width - m.Width) * 0.5f));
                float ty = MathF.Floor(rect.Y + ((rect.Height - m.Height) * 0.5f));
                spriteBatch.DrawOutlinedString(font, full, new Vector2(tx, ty), ChatLogPainter.Fade(color, act), outline, TabScale);
            }
            else
            {
                captionMask |= (byte)(1 << t);
            }
        }

        if (captionMask != 0)
        {
            for (int t = 0; t < ChatTabs.Count; t++)
            {
                if ((captionMask & (1 << t)) == 0)
                {
                    continue;
                }

                ChatTab tab = (ChatTab)t;
                RectangleF rect = ChatPanelLayout.GetTabRect(in panel, tab);
                bool muted = tab == ChatTab.Guild && !_state.InGuild;
                ColorRgba color = tab == _state.View.Tab ? UiPalette.TextWarm : muted ? UiPalette.TextMuted : UiPalette.TextPrimary;
                UiText.DrawCenteredTruncatedText(spriteBatch, captionFont, ChatLineFormatter.TabLabel(tab), in rect, rect.Width - 4f, ChatLogPainter.Fade(color, act), outline, 1f);
            }
        }

        if (_state.Offers.HasOpen)
        {
            RectangleF mark = GetOfferMarkRect(in panel);
            float markWidth = font.MeasureString(OfferMark, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width;
            float markY = mark.Y + MathF.Floor((mark.Height - (font.LineHeight * UiMetrics.CaptionScale)) * 0.5f);
            spriteBatch.DrawOutlinedString(font, OfferMark, new Vector2(MathF.Floor(mark.X + ((mark.Width - markWidth) * 0.5f)), markY), ChatLogPainter.Fade(UiPalette.TextPrimary, act), outline, UiMetrics.CaptionScale);
        }

        Span<char> digits = stackalloc char[4];
        for (int t = 0; t < ChatTabs.Count; t++)
        {
            ChatTab tab = (ChatTab)t;
            int unread = _state.Log.Unread(tab);
            int written = unread > 0 ? GameText.Numbers.Quantity(Math.Min(unread, 99), digits) : 0;
            if (written > 0)
            {
                RectangleF rect = ChatPanelLayout.GetTabRect(in panel, tab);
                ReadOnlySpan<char> badge = digits[..written];
                float w = font.MeasureString(badge, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width;
                RectangleF pill = GetBadgeRect(in rect, w);
                float y = pill.Y + MathF.Floor((pill.Height - (font.LineHeight * UiMetrics.CaptionScale)) * 0.5f);
                spriteBatch.DrawOutlinedString(font, badge, new Vector2(MathF.Floor(pill.X + ((pill.Width - w) * 0.5f)), y), ChatLogPainter.Fade(UiPalette.TextPrimary, act), outline, UiMetrics.CaptionScale);
            }
        }
    }

    /// <summary>Gets the unread pill over a tab's top-right corner, kept inside the tab so it never reaches the next one.</summary>
    internal static RectangleF GetBadgeRect(in RectangleF tab, float textWidth)
    {
        float w = MathF.Min(tab.Width * 0.5f, MathF.Max(BadgeHeight, MathF.Ceiling(textWidth) + 6f));
        return new RectangleF(tab.Right - w - 1f, tab.Y - (BadgeHeight * 0.5f) - 1f, w, BadgeHeight);
    }

    internal void DrawBadgePills(GeometryBatch batch, in RectangleF panel, BitmapFont? font, float act)
    {
        if (act <= 0.01f || font is null)
        {
            return;
        }

        if (_state.Offers.HasOpen)
        {
            RectangleF mark = GetOfferMarkRect(in panel);
            batch.FillCircle(new Vector2(mark.X + (mark.Width * 0.5f), mark.Y + (mark.Height * 0.5f)), mark.Height * 0.5f, ChatLogPainter.Fade(UiPalette.BorderActive, act), 16);
        }

        Span<char> digits = stackalloc char[4];
        Span<Vector2> stadium = stackalloc Vector2[12];
        for (int t = 0; t < ChatTabs.Count; t++)
        {
            int unread = _state.Log.Unread((ChatTab)t);
            int written = unread > 0 ? GameText.Numbers.Quantity(Math.Min(unread, 99), digits) : 0;
            if (written == 0)
            {
                continue;
            }

            float w = font.MeasureString(digits[..written], TextLayoutOptions.Default, UiMetrics.CaptionScale).Width;
            RectangleF pill = GetBadgeRect(ChatPanelLayout.GetTabRect(in panel, (ChatTab)t), w);
            float r = pill.Height * 0.5f;
            float leftCx = pill.X + r;
            float rightCx = MathF.Max(leftCx, pill.Right - r);
            float cy = pill.Y + r;
            ColorRgba fill = ChatLogPainter.Fade(UiPalette.BadgeFill, act);
            for (int i = 0; i < 6; i++)
            {
                float angle = MathF.PI * (0.5f + (i / 5f));
                stadium[i] = new Vector2(leftCx + (MathF.Cos(angle) * r), cy + (MathF.Sin(angle) * r));
            }

            for (int i = 0; i < 6; i++)
            {
                float angle = MathF.PI * (-0.5f + (i / 5f));
                stadium[6 + i] = new Vector2(rightCx + (MathF.Cos(angle) * r), cy + (MathF.Sin(angle) * r));
            }

            batch.FillConvexPolygon(stadium, fill);
        }
    }

    private static ColorRgba TabAccentColor(ChatTab tab) => tab switch
    {
        ChatTab.World => ChatLineFormatter.WorldColor,
        ChatTab.Nearby => ChatLineFormatter.NearbyColor,
        ChatTab.Whisper => ChatLineFormatter.WhisperColor,
        ChatTab.Guild => ChatLineFormatter.GuildColor,
        ChatTab.System => ChatLineFormatter.SystemColor,
        ChatTab.All or _ => UiPalette.BorderActive,
    };
}
