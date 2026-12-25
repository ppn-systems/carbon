// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>A card's text broken at a space onto at most two lines, again only when the text, width or font changes.</summary>
internal sealed class HudTwoLineText
{
    private string? _source;
    private float _width;
    private float _scale;
    private BitmapFont? _font;

    /// <summary>Gets the first line.</summary>
    public string First { get; private set; } = string.Empty;

    /// <summary>Gets the rest, which the drawing truncates when it still does not fit; empty for one line.</summary>
    public string Second { get; private set; } = string.Empty;

    /// <summary>Gets how many lines the text takes.</summary>
    public int Lines => this.Second.Length > 0 ? 2 : 1;

    /// <summary>Lays <paramref name="text"/> out in <paramref name="width"/>.</summary>
    public void Fit(BitmapFont font, string text, float width, float scale)
    {
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(text);
        if (ReferenceEquals(text, _source) && ReferenceEquals(font, _font) && width == _width && scale == _scale)
        {
            return;
        }

        _source = text;
        _font = font;
        _width = width;
        _scale = scale;
        this.First = text;
        this.Second = string.Empty;
        if (font.MeasureString(text, TextLayoutOptions.Default, scale).Width <= width)
        {
            return;
        }

        int split = -1;
        for (int space = text.IndexOf(' ', StringComparison.Ordinal); space > 0; space = text.IndexOf(' ', space + 1))
        {
            if (font.MeasureString(text.AsSpan(0, space), TextLayoutOptions.Default, scale).Width > width)
            {
                break;
            }

            split = space;
        }

        if (split > 0)
        {
            this.First = text[..split].TrimEnd();
            this.Second = text[(split + 1)..].TrimStart();
        }
    }
}
