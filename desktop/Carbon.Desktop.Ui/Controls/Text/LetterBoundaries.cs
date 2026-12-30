// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;

namespace Carbon.Desktop.Ui.Controls.Text;

/// <summary>Where the letters of a line begin and end: a letter is a text element, with its marks, or a surrogate pair.</summary>
internal static class LetterBoundaries
{
    /// <summary>Gets the start of the letter before <paramref name="index"/>; 0 at the start of the line.</summary>
    public static int Before(string text, int index)
    {
        int start = 0;
        while (start < index)
        {
            int next = After(text, start);
            if (next >= index)
            {
                break;
            }

            start = next;
        }

        return start;
    }

    /// <summary>Gets the end of the letter that starts at <paramref name="start"/>; the length at the end of the line.</summary>
    public static int After(string text, int start) =>
        start >= text.Length ? text.Length : start + StringInfo.GetNextTextElementLength(text.AsSpan(start));

    /// <summary>Gets the first place between two letters at or after <paramref name="index"/>.</summary>
    public static int AtOrAfter(string text, int index)
    {
        int at = 0;
        while (at < index && at < text.Length)
        {
            at = After(text, at);
        }

        return at;
    }
}
