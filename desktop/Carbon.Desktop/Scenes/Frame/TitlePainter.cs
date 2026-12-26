// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Scenes.Frame;

/// <summary>The name of the game on the title screen and the splash line under it.</summary>
internal sealed class TitlePainter(TitleSplash splash)
{
    private static readonly ColorRgba s_splashColor = new(248, 224, 132, 255);

    /// <summary>Gets the top of the title block.</summary>
    public static float Top(int canvasHeight) => MathF.Floor(canvasHeight * 0.18f);

    /// <summary>
    /// Draws the title, <paramref name="arrival"/> (0 to 1) arrived. The splash line breathes while
    /// <paramref name="pulse"/> is given, as seconds on screen.
    /// </summary>
    public void Draw(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        BitmapFont wordmark,
        BitmapFont font,
        Vector2 canvas,
        float arrival,
        float? pulse)
    {
        float top = Top((int)canvas.Y);
        TitleWordmark.Draw(spriteBatch, skin, wordmark, GameText.Get("login.title"), canvas.X * 0.5f, top, arrival);

        string line = splash.Resolve();
        float scale = pulse is { } seconds ? 1.0f + (0.032f * MathF.Sin(seconds * 3.4f)) : 1.0f;
        TextMeasureOutcome measured = font.MeasureString(line, TextLayoutOptions.Default, scale);
        float x = MathF.Floor((canvas.X - measured.Width) * 0.5f);
        float y = MathF.Floor(top + TitleWordmark.SubtitleOffset - ((measured.Height - font.LineHeight) * 0.5f));
        spriteBatch.DrawOutlinedString(
            font, line, new Vector2(x, y), s_splashColor.WithAlphaFactor(arrival), UiPalette.TextOutline.WithAlphaFactor(arrival), 1, scale);
    }
}
