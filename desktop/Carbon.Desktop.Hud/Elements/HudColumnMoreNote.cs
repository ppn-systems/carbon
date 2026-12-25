// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>The words "+N more" at the right of the title line of the column's last card.</summary>
internal sealed class HudColumnMoreNote
{
    /// <summary>Distance from a card's top to its title line.</summary>
    internal const float Inset = 6f;

    /// <summary>Room a title line leaves for the note.</summary>
    internal const float Room = 64f;

    private const float Padding = 10f;

    private (int Count, int Language) _key;
    private string _text = string.Empty;

    public void Draw(SpriteBatch spriteBatch, BitmapFont font, int viewportWidth, float top, int count)
    {
        if (count <= 0)
        {
            return;
        }

        if (_key != (count, GameText.Current.Version))
        {
            _key = (count, GameText.Current.Version);
            _text = GameText.Format("hud.column.more", new TextArg("count", count.ToString(CultureInfo.InvariantCulture)));
        }

        float width = font.MeasureString(_text, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width;
        float right = viewportWidth - HudColumnLayout.EdgeMargin - Padding;
        spriteBatch.DrawOutlinedString(font, _text, new Vector2(MathF.Floor(right - width), top), UiPalette.TextMuted, UiPalette.TextOutline, 1, UiMetrics.CaptionScale);
    }
}
