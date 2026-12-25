// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Ui.Menu;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Scenes.Loading;

/// <summary>The words under the chunk square, on one line or, when they need it, on two.</summary>
internal static class LoadingMessage
{
    public const float Width = 620f;
    public const float LineHeight = 22f;

    /// <summary>Draws <paramref name="message"/> as an error, centred on <paramref name="line"/> and the line under it.</summary>
    public static void Draw(SpriteBatch spriteBatch, BitmapFont font, HudTwoLineText lines, string message, RectangleF line, ColorRgba outline)
    {
        ArgumentNullException.ThrowIfNull(lines);
        lines.Fit(font, message, Width, 1f);
        UiText.DrawCenteredTruncatedText(spriteBatch, font, lines.First, in line, line.Width, MenuPalette.ErrorText, outline, 1f);
        if (lines.Second.Length > 0)
        {
            line = line with { Y = line.Y + LineHeight };
            UiText.DrawCenteredTruncatedText(spriteBatch, font, lines.Second, in line, line.Width, MenuPalette.ErrorText, outline, 1f);
        }
    }
}
