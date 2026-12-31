// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Economy.PlayerTrade;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Social.Invitations;

/// <summary>
/// Draws one invitation card in the three passes of the HUD: who asks, what for (a glyph and a short word), the time left
/// as a bar, and the buttons. It keeps no state.
/// </summary>
internal static class InvitationCardPainter
{
    private const float TimeBarHeight = 3f;

    private static readonly ColorRgba s_timeTrack = new(255, 255, 255, 22);

    public static PlayerTradeGlyph GlyphOf(InvitationKind kind) => kind switch
    {
        InvitationKind.Duel => PlayerTradeGlyph.Duel,
        InvitationKind.Party => PlayerTradeGlyph.Party,
        InvitationKind.Trade or _ => PlayerTradeGlyph.Trade,
    };

    public static string WordKey(in Invitation invitation) => invitation.IsOwn
        ? "invite.waiting"
        : invitation.Kind switch
        {
            InvitationKind.Duel => "invite.duel",
            InvitationKind.Party => "invite.party",
            InvitationKind.Trade or _ => "invite.trade",
        };

    public static void DrawSkin(
        SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF card, in Invitation invitation, Vector2? mouse, bool pointerDown, float opacity)
    {
        ColorRgba edge = invitation.IsOwn ? UiPalette.TextMuted : UiPalette.Ember;
        HudPlate.Draw(spriteBatch, skin, in card, edge: edge, opacity: opacity);
        if (!invitation.IsOwn)
        {
            DrawButton(spriteBatch, skin, InvitationLayout.Accept(in card), UiButtonKind.Primary, mouse, pointerDown, opacity);
        }

        DrawButton(spriteBatch, skin, InvitationLayout.Dismiss(in card), UiButtonKind.Secondary, mouse, pointerDown, opacity);
    }

    public static void DrawGeometry(GeometryBatch batch, in RectangleF card, in Invitation invitation, DateTimeOffset now, float opacity)
    {
        PlayerTradeGlyphs.Draw(
            batch,
            GlyphOf(invitation.Kind),
            InvitationLayout.Glyph(in card),
            UiPalette.TextWarm.WithAlphaFactor(opacity),
            UiPalette.TextPrimary.WithAlphaFactor(opacity));
        ColorRgba glyph = UiPalette.TextPrimary.WithAlphaFactor(opacity);
        if (!invitation.IsOwn)
        {
            PlayerTradeGlyphs.Draw(batch, PlayerTradeGlyph.Check, InvitationLayout.Accept(in card), glyph, glyph);
        }

        PlayerTradeGlyphs.Draw(batch, PlayerTradeGlyph.Cross, InvitationLayout.Dismiss(in card), glyph, glyph);

        float left = card.X + HudPlate.EdgeWidth;
        float width = card.Right - left;
        float y = card.Bottom - TimeBarHeight;
        batch.FillRectangle(new RectangleF(left, y, width, TimeBarHeight), s_timeTrack.WithAlphaFactor(opacity));
        batch.FillRectangle(
            new RectangleF(left, y, MathF.Round(width * invitation.ShareLeft(now)), TimeBarHeight),
            (invitation.IsOwn ? UiPalette.TextMuted : UiPalette.Ember).WithAlphaFactor(opacity));
    }

    public static void DrawText(SpriteBatch spriteBatch, BitmapFont font, in RectangleF card, in Invitation invitation, float opacity)
    {
        ColorRgba outline = UiPalette.TextOutline.WithAlphaFactor(opacity);
        RectangleF name = InvitationLayout.Name(in card, invitation.IsOwn);
        UiText.DrawTruncatedOutlinedString(
            spriteBatch, font, invitation.Name, new Vector2(name.X, name.Y), name.Width,
            UiPalette.TextPrimary.WithAlphaFactor(opacity), outline, UiMetrics.BodyScale);
        UiText.DrawTruncatedOutlinedString(
            spriteBatch, font, GameText.Get(WordKey(in invitation)), new Vector2(name.X, name.Bottom), name.Width,
            UiPalette.TextMuted.WithAlphaFactor(opacity), outline, UiMetrics.CaptionScale);
    }

    /// <summary>Draws the whole name, when the card cuts it and the pointer rests on it.</summary>
    public static void DrawTip(
        SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, in RectangleF card, in Invitation invitation, Vector2 mouse,
        int viewportWidth, int viewportHeight)
    {
        RectangleF name = InvitationLayout.Name(in card, invitation.IsOwn);
        RectangleF hover = new(name.X, card.Y, name.Width, card.Height);
        if (hover.Contains(mouse) && font.MeasureString(invitation.Name, TextLayoutOptions.Default, UiMetrics.BodyScale).Width > name.Width)
        {
            TextTip.Draw(spriteBatch, skin, font, invitation.Name, in name, viewportWidth, viewportHeight);
        }
    }

    private static void DrawButton(
        SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF bounds, UiButtonKind kind, Vector2? mouse, bool pointerDown, float opacity)
    {
        UiButtonState state = UiButton.Resolve(in bounds, mouse, pointerDown);
        UiButton.DrawFace(
            spriteBatch, skin, in bounds, UiButton.Fill(kind, state).WithAlphaFactor(opacity), state == UiButtonState.Pressed ? 1f : 0f, opacity);
    }
}
