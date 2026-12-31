// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Duels;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Economy.PlayerTrade;
using Carbon.Desktop.Hud.Status;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Social.Duels;

/// <summary>The banner itself: plate, names, bars, clock and the button that gives the duel up.</summary>
internal static class DuelBannerPainter
{
    private const float ClockScale = UiMetrics.TitleScale;

    public static void DrawSkin(
        SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF banner, DuelBoard board, Vector2? mouse, bool pointerDown)
    {
        float opacity = board.Opacity;
        HudPlate.Draw(spriteBatch, skin, in banner, accent: UiPalette.Ember, opacity: opacity);
        if (!board.CanGiveUp)
        {
            return;
        }

        RectangleF button = DuelBannerLayout.GiveUp(in banner);
        UiButtonState state = UiButton.Resolve(in button, mouse, pointerDown);
        UiButtonKind kind = state == UiButtonState.Normal ? UiButtonKind.Secondary : UiButtonKind.Danger;
        UiButton.DrawFace(
            spriteBatch, skin, in button, UiButton.Fill(kind, state).WithAlphaFactor(opacity), state == UiButtonState.Pressed ? 1f : 0f, opacity);
    }

    public static void DrawGeometry(GeometryBatch batch, in RectangleF banner, DuelBoard board)
    {
        float opacity = board.Opacity;
        DuelSide own = board.Own;
        DuelSide theirs = board.Theirs;
        DuelBarPainter.Draw(batch, DuelBannerLayout.Bar(in banner, own: true), in own, fromLeft: true, opacity);
        DuelBarPainter.Draw(batch, DuelBannerLayout.Bar(in banner, own: false), in theirs, fromLeft: false, opacity);
        if (board.CanGiveUp)
        {
            ColorRgba flag = UiPalette.TextPrimary.WithAlphaFactor(opacity);
            PlayerTradeGlyphs.Draw(batch, PlayerTradeGlyph.Surrender, DuelBannerLayout.GiveUp(in banner), flag, flag);
        }

        ColorRgba emblem = UiPalette.TextWarm.WithAlphaFactor(opacity);

        // Between the bars stands the clock of the fight; before it, the crossed swords.
        if (board.Phase == DuelPhase.Countdown && board.Ending == DuelResult.None)
        {
            PlayerTradeGlyphs.Draw(batch, PlayerTradeGlyph.Duel, DuelBannerLayout.Clock(in banner), emblem, UiPalette.TextPrimary.WithAlphaFactor(opacity));
        }
    }

    public static void DrawText(SpriteBatch spriteBatch, BitmapFont font, in RectangleF banner, DuelBoard board, Vector2? mouse)
    {
        float opacity = board.Opacity;
        ColorRgba outline = UiPalette.TextOutline.WithAlphaFactor(opacity);
        RectangleF own = DuelBannerLayout.Name(in banner, own: true);
        UiText.DrawTruncatedOutlinedString(
            spriteBatch, font, board.OwnName, new Vector2(own.X, own.Y), own.Width, UiPalette.TextPrimary.WithAlphaFactor(opacity), outline, UiMetrics.BodyScale);
        DrawRightAligned(spriteBatch, font, board, DuelBannerLayout.Name(in banner, own: false), outline, opacity);
        if (board.Phase != DuelPhase.Countdown || board.Ending != DuelResult.None)
        {
            RectangleF clock = DuelBannerLayout.Clock(in banner);
            UiText.DrawCenteredText(
                spriteBatch, font, MatchClock.Format(board.Clock), in clock, UiPalette.TextPrimary.WithAlphaFactor(opacity), outline, ClockScale);
        }

        RectangleF button = DuelBannerLayout.GiveUp(in banner);
        if (board.CanGiveUp && mouse is { } at && button.Contains(at))
        {
            Controls.DrawTip(spriteBatch, font, GameText.Get("duel.forfeit"), in button, opacity);
        }
    }

    private static void DrawRightAligned(
        SpriteBatch spriteBatch, BitmapFont font, DuelBoard board, in RectangleF box, ColorRgba outline, float opacity)
    {
        ColorRgba color = (board.Theirs.IsStale ? UiPalette.TextMuted : UiPalette.TextPrimary).WithAlphaFactor(opacity);
        float width = MathF.Min(box.Width, font.MeasureString(board.OpponentName, TextLayoutOptions.Default, UiMetrics.BodyScale).Width);
        UiText.DrawTruncatedOutlinedString(
            spriteBatch, font, board.OpponentName, new Vector2(MathF.Floor(box.Right - width), box.Y), box.Width, color, outline, UiMetrics.BodyScale);
    }

    // The one word under the button while the pointer rests on it.
    private static class Controls
    {
        public static void DrawTip(SpriteBatch spriteBatch, BitmapFont font, string word, in RectangleF anchor, float opacity)
        {
            spriteBatch.DrawOutlinedString(
                font,
                word,
                new Vector2(anchor.X, anchor.Bottom + UiMetrics.Space3),
                UiPalette.TextPrimary.WithAlphaFactor(opacity),
                UiPalette.TextOutline.WithAlphaFactor(opacity),
                UiMetrics.CaptionScale);
        }
    }
}
