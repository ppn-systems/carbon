// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Social.Duels;

/// <summary>
/// The calls in the middle of the screen: three, two, one and the word for the start, each struck in large display type and
/// settling, and the one line with its number for a player outside the ring.
/// </summary>
internal static class DuelCallPainter
{
    private const float NumberScale = 4.6f;
    private const float WordScale = 2.8f;
    private const float ReturnScale = 2.6f;
    private const float StrikeOver = 0.7f;

    private static readonly string[] s_numbers = ["0", "1", "2", "3", "4", "5", "6", "7", "8", "9"];

    public static void DrawSkin(
        SpriteBatch spriteBatch, NineSliceUiSkin skin, DuelBoard board, int viewportWidth, int viewportHeight)
    {
        if (board.ReturnSeconds > 0 && board.Number == 0)
        {
            RectangleF plate = DuelBannerLayout.ReturnPlate(viewportWidth, viewportHeight);
            HudPlate.Draw(spriteBatch, skin, in plate, accent: UiPalette.Ember, opacity: board.Opacity);
        }
    }

    public static void DrawText(SpriteBatch spriteBatch, BitmapFont ui, BitmapFont display, BitmapFont numerals, DuelBoard board, int viewportWidth, int viewportHeight, bool reduceMotion)
    {
        float middle = MathF.Floor(viewportHeight * 0.2f);
        if (board.Number > 0)
        {
            Strike(spriteBatch, numerals, s_numbers[board.Number], viewportWidth, middle, NumberScale, board.NumberAge, UiPalette.TextWarm, reduceMotion);
        }
        else if (board.ShowsFightWord)
        {
            float fade = Math.Clamp((DuelBoard.FightWordSeconds - board.FightAge) / 0.15f, 0f, 1f);
            Strike(spriteBatch, display, GameText.Get("duel.start"), viewportWidth, middle, WordScale, board.FightAge, UiPalette.EmberLight.WithAlphaFactor(fade), reduceMotion);
        }

        if (board.ReturnSeconds > 0 && board.Number == 0)
        {
            float line = MathF.Floor(viewportHeight * 0.18f);
            Centred(spriteBatch, ui, GameText.Get("duel.return"), viewportWidth, line, UiMetrics.TitleScale, UiPalette.TextPrimary);
            Centred(spriteBatch, numerals, s_numbers[Math.Min(board.ReturnSeconds, s_numbers.Length - 1)], viewportWidth, line + 44f, ReturnScale, UiPalette.EmberLight);
        }
    }

    // Large at once, then down onto its size in the strike's time: the eye feels a blow, not a slide.
    private static void Strike(
        SpriteBatch spriteBatch, BitmapFont font, string text, int viewportWidth, float middle, float scale, float age, ColorRgba color, bool reduceMotion)
    {
        float grown = 1f;
        if (!reduceMotion)
        {
            grown = age < DuelBoard.StrikeSeconds
                ? 1f + (StrikeOver * (1f - UiMotion.EaseOutCubic(age / DuelBoard.StrikeSeconds)))
                : 1f;
        }

        float opacity = Math.Clamp(age / (DuelBoard.StrikeSeconds * 0.5f), 0f, 1f);
        Centred(spriteBatch, font, text, viewportWidth, middle, scale * grown, color.WithAlphaFactor(opacity));
    }

    private static void Centred(SpriteBatch spriteBatch, BitmapFont font, string text, int viewportWidth, float middle, float scale, ColorRgba color)
    {
        TextMeasureOutcome size = font.MeasureString(text, TextLayoutOptions.Default, scale);
        Vector2 at = new(MathF.Floor((viewportWidth - size.Width) * 0.5f), MathF.Floor(middle - (size.Height * 0.5f)));
        spriteBatch.DrawOutlinedString(font, text, at, color, UiPalette.TextOutline.WithAlphaFactor(color.A / 255f), scale);
    }
}
