// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities.Duels;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Banners;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Social.Duels;

/// <summary>
/// The ending under the banner: victory, defeat or draw as one word with the other's name. A victory throws the spark of
/// the realm's banner in brass; a defeat has none.
/// </summary>
internal sealed class DuelEndingPainter
{
    private const float WordScale = 2.1f;
    private const int Motes = 24;
    private const float MoteSize = 3f;
    private const float MoteSeconds = 1.2f;
    private const float SparkHalf = 150f;

    private readonly CachedLabel<(string Name, int Language)> _against = new();

    public static string WordKey(DuelResult result) => result switch
    {
        DuelResult.Victory => "duel.banner.victory",
        DuelResult.Defeat => "duel.banner.defeat",
        DuelResult.Draw => "duel.banner.draw",
        DuelResult.None or DuelResult.Cancelled or DuelResult.Declined or DuelResult.Expired or DuelResult.TooFar or DuelResult.Busy
            or DuelResult.InCombat or DuelResult.Dead or DuelResult.NotHere or DuelResult.Blocked or DuelResult.RateLimited
            or DuelResult.NotFound or _ => "duel.banner.draw",
    };

    public static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF banner, DuelBoard board)
    {
        if (board.Ending == DuelResult.None)
        {
            return;
        }

        RectangleF plate = DuelBannerLayout.EndingPlate(in banner);
        HudPlate.Draw(spriteBatch, skin, in plate, opacity: board.Opacity * Math.Clamp(board.EndingAge / DuelBoard.EnterSeconds, 0f, 1f));
    }

    public static void DrawGeometry(GeometryBatch batch, BitmapFont display, in RectangleF banner, DuelBoard board, bool reduceMotion)
    {
        if (board.Ending != DuelResult.Victory || reduceMotion)
        {
            return;
        }

        float textHalf = display.MeasureString(GameText.Get(WordKey(board.Ending)), TextLayoutOptions.Default, WordScale).Width * 0.5f;
        float centre = banner.X + (banner.Width * 0.5f);
        float foot = banner.Bottom + DuelBannerLayout.EndingHeight - 12f;
        float t = board.EndingAge / MoteSeconds;
        for (int i = 0; i < Motes; i++)
        {
            (float x, float y, float alpha) = LevelUpBannerWidget.Mote(i, t, textHalf, SparkHalf);
            batch.FillRectangle(
                new RectangleF(MathF.Floor(centre + x), MathF.Floor(foot + y), MoteSize, MoteSize),
                UiPalette.TextWarm.WithAlphaFactor(alpha * board.Opacity));
        }
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont ui, BitmapFont display, in RectangleF banner, DuelBoard board)
    {
        if (board.Ending == DuelResult.None)
        {
            return;
        }

        float opacity = board.Opacity * Math.Clamp(board.EndingAge / DuelBoard.EnterSeconds, 0f, 1f);
        ColorRgba outline = UiPalette.TextOutline.WithAlphaFactor(opacity);
        ColorRgba color = board.Ending == DuelResult.Victory ? UiPalette.TextWarm
            : UiPalette.TextPrimary;
        RectangleF word = new(banner.X, banner.Bottom + 16f, banner.Width, 36f);
        UiText.DrawCenteredText(
            spriteBatch, display, GameText.Get(WordKey(board.Ending)), in word, color.WithAlphaFactor(opacity), outline, WordScale);
        string against = _against.Get(
            (board.OpponentName, GameText.Current.Version), static k => GameText.Format("duel.banner.against", new TextArg("name", k.Name)));
        RectangleF name = new(banner.X, word.Bottom + 4f, banner.Width, 18f);
        UiText.DrawCenteredText(spriteBatch, ui, against, in name, UiPalette.TextPrimary.WithAlphaFactor(opacity), outline, UiMetrics.BodyScale);
    }
}
