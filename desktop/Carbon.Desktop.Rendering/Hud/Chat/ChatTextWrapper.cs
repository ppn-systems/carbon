// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Desktop.Rendering.Hud.Chat;

/// <summary>
/// Breaks a chat line into rows no wider than the log (ADR-058): at the last space that fits, or inside a word that is
/// wider than a whole row on its own (a long link or a run of letters never overflows the panel). Never splits a
/// surrogate pair. Each row is a (start, length) slice of the line.
/// </summary>
internal static class ChatTextWrapper
{
    /// <summary>Appends the rows of <paramref name="text"/> to <paramref name="rows"/>.</summary>
    /// <param name="text">The line.</param>
    /// <param name="maxWidth">Row width.</param>
    /// <param name="measure">Width of a span.</param>
    /// <param name="rows">Receives (start, length) per row.</param>
    /// <returns>The number of rows added (at least 1).</returns>
    internal static int Wrap(string text, float maxWidth, ChatTextMeasure measure, List<(int Start, int Length)> rows)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(measure);
        ArgumentNullException.ThrowIfNull(rows);
        int added = 0;
        int start = 0;
        while (start < text.Length)
        {
            int end = FitEnd(text, start, maxWidth, measure);
            int next = end;
            if (end < text.Length)
            {
                int space = text.LastIndexOf(' ', end - 1, end - start);

                // Break at the last space, unless the word after it would not fit a whole row either: then fill this row
                // and cut inside that word (no half-empty row before a long word).
                if (space > start && !IsWiderThanRow(text, space + 1, maxWidth, measure))
                {
                    end = space;
                    next = space + 1;
                }
            }

            rows.Add((start, end - start));
            added++;
            start = next;
            while (start < text.Length && text[start] == ' ')
            {
                start++;
            }
        }

        if (added == 0)
        {
            rows.Add((0, 0));
            added = 1;
        }

        return added;
    }

    private static bool IsWiderThanRow(string text, int wordStart, float maxWidth, ChatTextMeasure measure)
    {
        int wordEnd = text.IndexOf(' ', wordStart);
        int length = (wordEnd < 0 ? text.Length : wordEnd) - wordStart;
        return length > 0 && measure(text.AsSpan(wordStart, length)) > maxWidth;
    }

    /// <summary>Gets the end (exclusive) of the longest slice from <paramref name="start"/> that fits, at least one character.</summary>
    private static int FitEnd(string text, int start, float maxWidth, ChatTextMeasure measure)
    {
        if (measure(text.AsSpan(start)) <= maxWidth)
        {
            return text.Length;
        }

        // Binary search on the slice length; widths only grow with length.
        int lo = 1;
        int hi = text.Length - start;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) / 2;
            if (measure(text.AsSpan(start, mid)) <= maxWidth)
            {
                lo = mid;
            }
            else
            {
                hi = mid - 1;
            }
        }

        int end = start + lo;
        if (end < text.Length && char.IsLowSurrogate(text[end]) && end - start > 1)
        {
            end--;
        }
        else if (end < text.Length && char.IsLowSurrogate(text[end]))
        {
            end++;
        }

        return end;
    }
}
