// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Social;

/// <summary>
/// Centered top-overlay confirmation dialog guarding destructive friend/guild actions (ADR-066).
/// </summary>
internal static class SocialConfirmDialog
{
    public const float BoxWidth = 340f;
    public const float BoxHeight = 152f;

    public static void ComputeRects(
        int viewportWidth,
        int viewportHeight,
        out RectangleF windowRect,
        out RectangleF boxRect,
        out RectangleF confirmRect,
        out RectangleF cancelRect)
    {
        windowRect = SocialModalLayout.WindowRect(viewportWidth, viewportHeight);
        float scale = SocialModalLayout.Scale(viewportWidth, viewportHeight);
        float w = MathF.Round(BoxWidth * scale);
        float h = MathF.Round(BoxHeight * scale);
        float x = MathF.Floor(windowRect.X + ((windowRect.Width - w) * 0.5f));
        float y = MathF.Floor(windowRect.Y + ((windowRect.Height - h) * 0.5f));
        boxRect = new RectangleF(x, y, w, h);

        float pad = MathF.Round(16f * scale);
        float btnW = MathF.Floor((w - (pad * 3f)) * 0.5f);
        float btnH = MathF.Round(30f * scale);
        float btnY = boxRect.Bottom - pad - btnH;
        confirmRect = new RectangleF(boxRect.X + pad, btnY, btnW, btnH);
        cancelRect = new RectangleF(confirmRect.Right + pad, btnY, btnW, btnH);
    }

    public static void DrawTopOverlayGeometry(
        GeometryBatch batch,
        SocialModalState state,
        int viewportWidth,
        int viewportHeight,
        Vector2? mousePos)
    {
        if (!state.HasConfirmDialog)
        {
            return;
        }

        ComputeRects(viewportWidth, viewportHeight, out RectangleF windowRect, out RectangleF boxRect, out RectangleF confirmRect, out RectangleF cancelRect);
        batch.FillRectangle(windowRect, new ColorRgba(4, 6, 12, 165));
        batch.FillRectangle(boxRect, UiPalette.WindowFill);
        batch.DrawRectangle(boxRect, UiPalette.BorderActive, 1.5f);
        batch.FillRectangle(new RectangleF(boxRect.X + 1f, boxRect.Y + 1f, boxRect.Width - 2f, 2f), UiPalette.BorderActive);

        bool danger = state.ConfirmKind is SocialConfirmKind.RemoveFriend or SocialConfirmKind.KickMember or SocialConfirmKind.LeaveGuild or SocialConfirmKind.DisbandGuild;
        bool hoverConfirm = mousePos is { } mp && confirmRect.Contains(mp);
        bool hoverCancel = mousePos is { } mp2 && cancelRect.Contains(mp2);

        ColorRgba confirmFill = danger
            ? (hoverConfirm ? UiPalette.DangerHoverFill : UiPalette.DangerFill)
            : (hoverConfirm ? UiPalette.ConfirmHoverFill : UiPalette.ConfirmFill);
        ColorRgba confirmBorder = danger ? UiPalette.DangerBorder : UiPalette.ConfirmBorder;
        batch.FillRectangle(confirmRect, confirmFill);
        batch.DrawRectangle(confirmRect, confirmBorder, 1f);

        batch.FillRectangle(cancelRect, hoverCancel ? UiPalette.SlotHoverFill : UiPalette.CardFill);
        batch.DrawRectangle(cancelRect, UiPalette.BorderOuter, 1f);
    }

    public static void DrawTopOverlayText(
        SpriteBatch spriteBatch,
        GameFontSet fonts,
        SocialModalState state,
        int viewportWidth,
        int viewportHeight)
    {
        if (!state.HasConfirmDialog)
        {
            return;
        }

        ComputeRects(viewportWidth, viewportHeight, out _, out RectangleF boxRect, out RectangleF confirmRect, out RectangleF cancelRect);
        (string title, string body, string confirmLabel) = Describe(state.ConfirmKind, state.ConfirmTarget);

        BitmapFont uiFont = fonts.Ui;
        float pad = 16f;
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch,
            uiFont,
            title.AsSpan(),
            new Vector2(MathF.Floor(boxRect.X + pad), MathF.Floor(boxRect.Y + 14f)),
            boxRect.Width - (pad * 2f),
            UiPalette.TextWarm,
            UiPalette.TextOutline,
            1f);

        TextLayoutOptions wrap = new(boxRect.Width - (pad * 2f), wordWrap: true);
        spriteBatch.DrawOutlinedString(
            uiFont,
            body.AsSpan(),
            new Vector2(MathF.Floor(boxRect.X + pad), MathF.Floor(boxRect.Y + 44f)),
            in wrap,
            UiPalette.TextPrimary,
            UiPalette.TextOutline,
            1,
            UiMetrics.BodyScale);

        SocialSkinPrimitives.DrawCenteredText(spriteBatch, uiFont, confirmLabel, in confirmRect, UiPalette.TextPrimary);
        SocialSkinPrimitives.DrawCenteredText(spriteBatch, uiFont, GameText.Get("social.confirm.cancel"), in cancelRect, UiPalette.TextPrimary);
    }

    private static readonly CachedText s_bodyText = new();

    private static (string Title, string Body, string ConfirmLabel) Describe(SocialConfirmKind kind, string target) => kind switch
    {
        SocialConfirmKind.RemoveFriend => (
            GameText.Get("social.confirm.remove_friend.title"),
            s_bodyText.Format("social.confirm.remove_friend.body", new TextArg("name", target)),
            GameText.Get("social.action.remove_friend")),
        SocialConfirmKind.KickMember => (
            GameText.Get("social.confirm.kick.title"),
            s_bodyText.Format("social.confirm.kick.body", new TextArg("name", target)),
            GameText.Get("social.action.kick")),
        SocialConfirmKind.TransferLeader => (
            GameText.Get("social.confirm.transfer.title"),
            s_bodyText.Format("social.confirm.transfer.body", new TextArg("name", target)),
            GameText.Get("social.action.make_leader")),
        SocialConfirmKind.LeaveGuild => (
            GameText.Get("social.confirm.leave.title"),
            GameText.Get("social.confirm.leave.body"),
            GameText.Get("social.guild.leave")),
        SocialConfirmKind.DisbandGuild => (
            GameText.Get("social.confirm.disband.title"),
            GameText.Get("social.confirm.disband.body"),
            GameText.Get("social.guild.disband")),
        SocialConfirmKind.None or _ => (string.Empty, string.Empty, string.Empty),
    };
}
