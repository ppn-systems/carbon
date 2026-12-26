// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>What a cut label must read, found the plain way: one string per candidate length.</summary>
internal static class CutText
{
    private const string Ellipsis = "..";

    /// <summary>The longest prefix of <paramref name="text"/> that still fits with ".." behind it.</summary>
    public static string Of(BitmapFont font, string text, float maxWidth, float scale)
    {
        if (string.IsNullOrEmpty(text) || maxWidth <= 8f)
        {
            return string.Empty;
        }

        if (font.MeasureString(text, TextLayoutOptions.Default, scale).Width <= maxWidth)
        {
            return text;
        }

        for (int len = text.Length - 1; len > 0; len--)
        {
            string candidate = string.Concat(text.AsSpan(0, len), Ellipsis);
            if (font.MeasureString(candidate, TextLayoutOptions.Default, scale).Width <= maxWidth)
            {
                return candidate;
            }
        }

        return Ellipsis;
    }
}
