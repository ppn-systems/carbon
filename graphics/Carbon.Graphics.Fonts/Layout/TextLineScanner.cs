// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Fonts.Atlases;
using Carbon.Graphics.Fonts.Model;

namespace Carbon.Graphics.Fonts.Layout;

/// <summary>
/// Scans character spans line-by-line, resolving explicit line breaks, kerning advances, and word wrapping
/// with zero heap allocations.
/// </summary>
internal static class TextLineScanner
{
    public static TextLineSlice ScanNextLine(
        BitmapFontAtlas atlas,
        ReadOnlySpan<char> text,
        int startIndex,
        float scale,
        float scaledSpace,
        float scaledTab,
        float scaledLetterSpacing,
        float maxWidth,
        bool wordWrap)
    {
        int lineScan = startIndex;
        float lineWidth = 0f;
        int lastSpaceIndex = -1;
        float widthAtLastSpace = 0f;
        char prevScanChar = '\0';

        while (lineScan < text.Length)
        {
            char c = text[lineScan];

            if (c == '\r')
            {
                int nextStart = (lineScan + 1 < text.Length && text[lineScan + 1] == '\n')
                    ? lineScan + 2
                    : lineScan + 1;
                return new TextLineSlice(startIndex, lineScan, nextStart, lineWidth, EndsWithNewline: true);
            }

            if (c == '\n')
            {
                return new TextLineSlice(startIndex, lineScan, lineScan + 1, lineWidth, EndsWithNewline: true);
            }

            if (c == '\t')
            {
                lineWidth += scaledTab + scaledLetterSpacing;
                prevScanChar = '\t';
                lineScan++;
                continue;
            }

            if (c == ' ')
            {
                lastSpaceIndex = lineScan;
                widthAtLastSpace = lineWidth;
                lineWidth += scaledSpace + scaledLetterSpacing;
                prevScanChar = ' ';
                lineScan++;
                continue;
            }

            float advance;
            if (atlas.TryGetGlyph(c, out FontGlyph scanGlyph))
            {
                float kerning = prevScanChar != '\0' ? atlas.GetKerning(prevScanChar, c) : 0f;
                advance = ((scanGlyph.XAdvance + kerning) * scale) + scaledLetterSpacing;
            }
            else
            {
                advance = scaledSpace + scaledLetterSpacing;
            }

            if (wordWrap && maxWidth > 0f && (lineWidth + advance) > maxWidth)
            {
                if (lastSpaceIndex >= startIndex)
                {
                    return new TextLineSlice(startIndex, lastSpaceIndex, lastSpaceIndex + 1, widthAtLastSpace, EndsWithNewline: false);
                }

                if (lineWidth > 0f)
                {
                    return new TextLineSlice(startIndex, lineScan, lineScan, lineWidth, EndsWithNewline: false);
                }
            }

            lineWidth += advance;
            prevScanChar = c;
            lineScan++;
        }

        return new TextLineSlice(startIndex, text.Length, text.Length, lineWidth, EndsWithNewline: false);
    }
}
