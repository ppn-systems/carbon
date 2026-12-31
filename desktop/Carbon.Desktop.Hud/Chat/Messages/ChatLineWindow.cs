// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Hud.Common.Labels;
using Carbon.Desktop.Ui.Controls.Text;

namespace Carbon.Desktop.Hud.Chat.Messages;

/// <summary>
/// Which part of a line longer than the box shows: it holds the caret and moves only when the caret leaves it. It is
/// worked out again only when the line, the caret, the room or the font changes.
/// </summary>
/// <param name="measure">The drawn width of a piece of text.</param>
internal sealed class ChatLineWindow(ChatTextMeasure measure)
{
    // How much of the room stays before a caret that went left out of the window, to read what it is coming to.
    private const float Lead = 0.25f;

    private string _text = string.Empty;
    private int _caret;
    private float _width;
    private object? _font;

    /// <summary>Gets where the shown part starts.</summary>
    public int Start { get; private set; }

    /// <summary>Gets where the shown part ends.</summary>
    public int End { get; private set; }

    /// <summary>Fits the window to the line.</summary>
    public void Fit(string text, int caret, float width, object font)
    {
        if (ReferenceEquals(text, _text) && caret == _caret && width == _width && ReferenceEquals(font, _font))
        {
            return;
        }

        _text = text;
        _caret = caret;
        _width = width;
        _font = font;
        if (measure(text) <= width)
        {
            this.Start = 0;
            this.End = text.Length;
            return;
        }

        int start = LetterBoundaries.AtOrAfter(text, this.Start);
        if (start > caret)
        {
            start = this.FirstStart(caret, width * Lead);
        }
        else if (measure(text.AsSpan(start, caret - start)) > width)
        {
            start = this.FirstStart(caret, width);
        }

        // No room stays empty at the right while letters wait at the left.
        this.Start = Math.Min(start, this.FirstStart(text.Length, width));
        int end = text.Length;
        while (end > caret && measure(text.AsSpan(this.Start, end - this.Start)) > width)
        {
            end = LetterBoundaries.Before(text, end);
        }

        this.End = end;
    }

    // The first letter from which the line up to end fits.
    private int FirstStart(int end, float width)
    {
        int start = 0;
        while (start < end && measure(_text.AsSpan(start, end - start)) > width)
        {
            start = LetterBoundaries.After(_text, start);
        }

        return start;
    }
}
