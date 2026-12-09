// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Social.Tabs;

/// <summary>
/// Server-synced blocked players tab with one-click unblock (ADR-066).
/// </summary>
internal sealed class SocialBlockedTab
{
    private readonly CachedText _headerText = new();
    public static void ComputeRects(in RectangleF content, float scale, out RectangleF leftPane, out RectangleF listRect, out RectangleF rightPane)
    {
        SocialModalLayout.SplitColumns(content, scale, out leftPane, out rightPane);
        float pad = MathF.Round(10f * scale);
        float headerH = MathF.Round(26f * scale);
        listRect = new RectangleF(leftPane.X + pad, leftPane.Y + pad + headerH, leftPane.Width - (pad * 2f), leftPane.Height - (pad * 2f) - headerH);
    }

    private static RectangleF UnblockRect(in RectangleF rowRect, float scale)
    {
        float btnW = MathF.Round(88f * scale);
        float btnH = MathF.Round(24f * scale);
        return new RectangleF(rowRect.Right - 8f - btnW, MathF.Floor(rowRect.Y + ((rowRect.Height - btnH) * 0.5f)), btnW, btnH);
    }

    public bool HandleClick(ISocialSession social, IChatSession? chatSession, SocialModalState state, in RectangleF content, float scale, Vector2 mouse)
    {
        ComputeRects(content, scale, out RectangleF leftPane, out RectangleF listRect, out RectangleF rightPane);
        if (listRect.Contains(mouse))
        {
            IReadOnlyList<string> blocked = social.Snapshot.BlockedPlayersOrEmpty;
            float rowH = MathF.Round(SocialModalLayout.RowHeight * scale);
            int visible = Math.Max(1, (int)(listRect.Height / rowH));
            int offset = Math.Clamp(state.ScrollRows, 0, Math.Max(0, blocked.Count - visible));
            float rowW = blocked.Count > visible ? listRect.Width - MathF.Round(10f * scale) : listRect.Width;
            int idx = offset + (int)((mouse.Y - listRect.Y) / rowH);
            if ((uint)idx < (uint)blocked.Count)
            {
                RectangleF rowRect = new(listRect.X, listRect.Y + ((idx - offset) * rowH), rowW, rowH - 2f);
                if (UnblockRect(rowRect, scale).Contains(mouse) && chatSession is not null)
                {
                    _ = chatSession.TrySetBlocked(blocked[idx], block: false);
                }
            }

            return true;
        }

        return leftPane.Contains(mouse) || rightPane.Contains(mouse);
    }

    public bool HandleScroll(ISocialSession social, SocialModalState state, in RectangleF content, float scale, Vector2 mouse, int delta)
    {
        ComputeRects(content, scale, out RectangleF leftPane, out RectangleF listRect, out _);
        if (!leftPane.Contains(mouse))
        {
            return false;
        }

        int count = social.Snapshot.BlockedPlayersOrEmpty.Count;
        float rowH = MathF.Round(SocialModalLayout.RowHeight * scale);
        int visible = Math.Max(1, (int)(listRect.Height / rowH));
        state.ScrollRows = MenuListScrollbar.StepWheel(state.ScrollRows, delta, count, visible);
        return true;
    }

    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        ISocialSession social,
        SocialModalState state,
        in RectangleF content,
        float scale,
        Vector2? mouse)
    {
        ComputeRects(content, scale, out RectangleF leftPane, out RectangleF listRect, out RectangleF rightPane);
        skin.DrawCard(spriteBatch, leftPane, UiPalette.BorderSubtle, bodyAlpha: 235);
        skin.DrawCard(spriteBatch, rightPane, UiPalette.BorderSubtle, bodyAlpha: 235);

        IReadOnlyList<string> blocked = social.Snapshot.BlockedPlayersOrEmpty;
        float rowH = MathF.Round(SocialModalLayout.RowHeight * scale);
        int visible = Math.Max(1, (int)(listRect.Height / rowH));
        int offset = Math.Clamp(state.ScrollRows, 0, Math.Max(0, blocked.Count - visible));
        state.ScrollRows = offset;
        float rowW = blocked.Count > visible ? listRect.Width - MathF.Round(10f * scale) : listRect.Width;

        for (int r = 0; r < visible && (offset + r) < blocked.Count; r++)
        {
            RectangleF rowRect = new(listRect.X, listRect.Y + (r * rowH), rowW, rowH - 2f);
            SocialSkinPrimitives.DrawRowSlot(spriteBatch, skin, rowRect, mouse is { } m && rowRect.Contains(m), false);
            RectangleF btn = UnblockRect(rowRect, scale);
            SocialSkinPrimitives.DrawButton(spriteBatch, skin, btn, true, mouse is { } mb && btn.Contains(mb));
        }
    }

    public void DrawGeometry(GeometryBatch batch, ISocialSession social, SocialModalState state, in RectangleF content, float scale)
    {
        ComputeRects(content, scale, out _, out RectangleF listRect, out _);
        IReadOnlyList<string> blocked = social.Snapshot.BlockedPlayersOrEmpty;
        float rowH = MathF.Round(SocialModalLayout.RowHeight * scale);
        int visible = Math.Max(1, (int)(listRect.Height / rowH));
        int offset = Math.Clamp(state.ScrollRows, 0, Math.Max(0, blocked.Count - visible));
        if (blocked.Count > visible)
        {
            RectangleF trackBounds = SocialModalLayout.ScrollbarTrackRect(listRect, scale);
            MenuListScrollbar.ComputeGeometry(trackBounds.X, trackBounds.Y, trackBounds.Height, blocked.Count, visible, offset, out RectangleF track, out RectangleF thumb);
            batch.FillRectangle(track, UiPalette.BarTrack);
            batch.FillRectangle(thumb, UiPalette.BorderOuter);
        }
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        GameFontSet fonts,
        ISocialSession social,
        SocialModalState state,
        in RectangleF content,
        float scale)
    {
        ComputeRects(content, scale, out RectangleF leftPane, out RectangleF listRect, out RectangleF rightPane);
        BitmapFont ui = fonts.Ui;
        BitmapFont cap = fonts.Caption;
        float pad = MathF.Round(10f * scale);

        IReadOnlyList<string> blocked = social.Snapshot.BlockedPlayersOrEmpty;
        string header = _headerText.Format("social.blocked.header", new TextArg("count", blocked.Count));
        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, ui, header.AsSpan(), new Vector2(MathF.Floor(leftPane.X + pad), MathF.Floor(leftPane.Y + pad)), leftPane.Width - (pad * 2f), UiPalette.TextWarm, UiPalette.TextOutline, UiMetrics.BodyScale);

        if (blocked.Count == 0)
        {
            SocialSkinPrimitives.DrawCenteredText(spriteBatch, cap, GameText.Get("social.empty.blocked"), in listRect, UiPalette.TextMuted);
        }
        else
        {
            float rowH = MathF.Round(SocialModalLayout.RowHeight * scale);
            int visible = Math.Max(1, (int)(listRect.Height / rowH));
            int offset = Math.Clamp(state.ScrollRows, 0, Math.Max(0, blocked.Count - visible));
            float rowW = blocked.Count > visible ? listRect.Width - MathF.Round(10f * scale) : listRect.Width;

            for (int r = 0; r < visible && (offset + r) < blocked.Count; r++)
            {
                RectangleF rowRect = new(listRect.X, listRect.Y + (r * rowH), rowW, rowH - 2f);
                RectangleF btn = UnblockRect(rowRect, scale);
                float maxW = Math.Max(60f, btn.X - rowRect.X - 16f);
                float ty = MathF.Floor(rowRect.Y + ((rowRect.Height - ui.LineHeight) * 0.5f));
                NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, ui, blocked[offset + r].AsSpan(), new Vector2(MathF.Floor(rowRect.X + 10f), ty), maxW, UiPalette.TextPrimary, UiPalette.TextOutline, UiMetrics.BodyScale);
                SocialSkinPrimitives.DrawCenteredText(spriteBatch, cap, GameText.Get("social.blocked.unblock"), in btn, UiPalette.TextPrimary);
            }
        }

        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, ui, GameText.Get("social.blocked.info_title").AsSpan(), new Vector2(MathF.Floor(rightPane.X + pad), MathF.Floor(rightPane.Y + pad)), rightPane.Width - (pad * 2f), UiPalette.TextWarm, UiPalette.TextOutline, UiMetrics.BodyScale);
        TextLayoutOptions wrap = new(rightPane.Width - (pad * 2f), wordWrap: true);
        spriteBatch.DrawOutlinedString(cap, GameText.Get("social.blocked.info_body").AsSpan(), new Vector2(MathF.Floor(rightPane.X + pad), MathF.Floor(rightPane.Y + 40f)), in wrap, UiPalette.TextMuted, UiPalette.TextOutline, 1, 1f);
    }
}
