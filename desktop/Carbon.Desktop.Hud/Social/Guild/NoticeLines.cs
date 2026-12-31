// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Social;
using Carbon.Desktop.Hud.Common.Labels;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Social.Guild;

/// <summary>A notice on four lines of the small font; what does not fit ends in dots on the last one.</summary>
internal sealed class NoticeLines
{
    public const int Count = 4;
    public const float Pitch = 14.5f;

    private readonly List<(int Start, int Length)> _rows = new(SocialLimits.MaxGuildNoticeLength);
    private readonly ChatTextMeasure _measure;
    private BitmapFont? _font;
    private string? _text;
    private float _width;

    public NoticeLines() => _measure = this.Measure;

    /// <summary>Draws <paramref name="text"/> from the top of <paramref name="bounds"/>.</summary>
    /// <returns><see langword="true"/> when part of it was cut.</returns>
    public bool Draw(SpriteBatch spriteBatch, BitmapFont font, string text, in RectangleF bounds, ColorRgba color)
    {
        this.Wrap(font, text, bounds.Width);
        for (int line = 0; line < Count && line < _rows.Count; line++)
        {
            (int start, int length) = _rows[line];

            // The last line takes all that is left, so the drawing ends it in dots.
            ReadOnlySpan<char> part = line == Count - 1 ? text.AsSpan(start) : text.AsSpan(start, length);
            SocialControls.Line(
                spriteBatch, font, part, bounds.X, bounds.Y + (line * Pitch), bounds.Width, color, UiMetrics.CaptionScale);
        }

        return _rows.Count > Count;
    }

    private void Wrap(BitmapFont font, string text, float width)
    {
        if (ReferenceEquals(_text, text) && ReferenceEquals(_font, font) && _width.Equals(width))
        {
            return;
        }

        _font = font;
        _text = text;
        _width = width;
        _rows.Clear();
        _ = ChatTextWrapper.Wrap(text, width, _measure, _rows);
    }

    private float Measure(ReadOnlySpan<char> text) =>
        _font!.MeasureString(text, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width;
}
