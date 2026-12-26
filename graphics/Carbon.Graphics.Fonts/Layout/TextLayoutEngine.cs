// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Atlases;
using Carbon.Graphics.Fonts.Model;

namespace Carbon.Graphics.Fonts.Layout;

/// <summary>
/// High-performance, zero-allocation text measurement and glyph layout engine.
/// Operates directly on <see cref="ReadOnlySpan{T}"/> of characters to eliminate GC allocations.
/// </summary>
public static class TextLayoutEngine
{
    /// <summary>
    /// Measures the total pixel dimensions and line statistics of the provided text.
    /// Zero heap allocation.
    /// </summary>
    /// <param name="atlas">The font atlas containing glyph definitions.</param>
    /// <param name="metrics">The font-wide metric values.</param>
    /// <param name="text">The character span to measure.</param>
    /// <param name="options">Layout constraints and spacing options.</param>
    /// <param name="scale">Scale multiplier (default 1.0).</param>
    /// <returns>A <see cref="TextMeasureOutcome"/> with the measured width, height, and line count.</returns>
    public static TextMeasureOutcome Measure(
        IFontAtlas atlas,
        in FontMetrics metrics,
        ReadOnlySpan<char> text,
        in TextLayoutOptions options,
        float scale = 1.0f)
    {
        ArgumentNullException.ThrowIfNull(atlas, nameof(atlas));

        if (text.IsEmpty || scale <= 0f)
        {
            return new TextMeasureOutcome(0f, 0f, 0);
        }

        float scaledSpace = metrics.SpaceWidth * scale;
        float scaledTab = metrics.TabWidth * scale;
        float scaledLetterSpacing = options.LetterSpacing * scale;

        float maxLineWidth = 0f;
        int lineCount = 0;
        int index = 0;

        while (index < text.Length)
        {
            TextLineSlice line = TextLineScanner.ScanNextLine(
                atlas,
                text,
                index,
                scale,
                scaledSpace,
                scaledTab,
                scaledLetterSpacing,
                options.MaxWidth,
                options.IsWordWrapEnabled);

            maxLineWidth = Math.Max(maxLineWidth, line.Width);
            lineCount++;
            if (line.EndsWithNewline && line.NextStartIndex == text.Length)
            {
                lineCount++;
            }

            index = line.NextStartIndex;
        }

        float totalHeight = ((lineCount * metrics.LineHeight)
            + (Math.Max(0, lineCount - 1) * options.LineSpacing)) * scale;

        return new TextMeasureOutcome(maxLineWidth, totalHeight, lineCount);
    }

    /// <summary>
    /// Layouts and submits glyph quads directly into the target <see cref="SpriteBatch"/>.
    /// Zero heap allocation on hot path.
    /// </summary>
    /// <param name="spriteBatch">The sprite batch to submit quads to.</param>
    /// <param name="atlas">The font atlas containing glyph textures.</param>
    /// <param name="metrics">The font-wide metrics.</param>
    /// <param name="text">The text characters to layout.</param>
    /// <param name="options">Layout constraints and alignment.</param>
    /// <param name="position">Top-left anchor position.</param>
    /// <param name="color">Text tint color.</param>
    /// <param name="scale">Scale multiplier.</param>
    /// <param name="footY">2.5D feet base Y coordinate for Y-sorting.</param>
    /// <param name="layer">Which cell of each glyph is drawn.</param>
    public static void LayoutAndDraw(
        SpriteBatch spriteBatch,
        IFontAtlas atlas,
        in FontMetrics metrics,
        ReadOnlySpan<char> text,
        in TextLayoutOptions options,
        Vector2 position,
        ColorRgba color,
        float scale = 1.0f,
        float footY = 0f,
        GlyphLayer layer = GlyphLayer.Face)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch, nameof(spriteBatch));
        ArgumentNullException.ThrowIfNull(atlas, nameof(atlas));

        if (text.IsEmpty || scale <= 0f)
        {
            return;
        }

        // A font re-baked for a UI scale draws each texel at 1/TexelsPerUnit layout units: one screen pixel.
        float texelsPerUnit = atlas.TexelsPerUnit;
        float glyphScale = scale / texelsPerUnit;
        Vector2 scaleVector = new(glyphScale, glyphScale);
        float scaledLineStep = (metrics.LineHeight + options.LineSpacing) * scale;
        float scaledSpace = metrics.SpaceWidth * scale;
        float scaledTab = metrics.TabWidth * scale;
        float scaledLetterSpacing = options.LetterSpacing * scale;
        float finalFootY = footY == 0f ? position.Y : footY;

        float referenceWidth = options.MaxWidth;
        if ((options.Alignment == TextAlignment.Center || options.Alignment == TextAlignment.Right) && referenceWidth <= 0f)
        {
            TextMeasureOutcome measure = Measure(atlas, metrics, text, options, scale);
            referenceWidth = measure.Width;
        }

        int index = 0;
        int currentLineIndex = 0;

        while (index < text.Length)
        {
            TextLineSlice line = TextLineScanner.ScanNextLine(
                atlas,
                text,
                index,
                scale,
                scaledSpace,
                scaledTab,
                scaledLetterSpacing,
                options.MaxWidth,
                options.IsWordWrapEnabled);

            float lineAlignOffset = ComputeAlignmentOffset(options.Alignment, referenceWidth, line.Width);
            float currentLineY = position.Y + (currentLineIndex * scaledLineStep);

            DrawLineGlyphs(
                spriteBatch,
                atlas,
                text[line.StartIndex..line.EndIndex],
                position.X + lineAlignOffset,
                currentLineY,
                color,
                scale,
                texelsPerUnit,
                scaleVector,
                scaledSpace,
                scaledTab,
                scaledLetterSpacing,
                finalFootY,
                layer);

            currentLineIndex++;
            index = line.NextStartIndex;
        }
    }

    private static float ComputeAlignmentOffset(TextAlignment alignment, float referenceWidth, float lineWidth) =>
        alignment switch
        {
            TextAlignment.Left => 0f,
            TextAlignment.Center => (referenceWidth - lineWidth) * 0.5f,
            TextAlignment.Right => referenceWidth - lineWidth,
            _ => 0f
        };

    private static void DrawLineGlyphs(
        SpriteBatch spriteBatch,
        IFontAtlas atlas,
        ReadOnlySpan<char> lineText,
        float startX,
        float lineY,
        ColorRgba color,
        float scale,
        float texelsPerUnit,
        Vector2 scaleVector,
        float scaledSpace,
        float scaledTab,
        float scaledLetterSpacing,
        float footY,
        GlyphLayer layer)
    {
        float invTexelsPerUnit = texelsPerUnit == 1f ? 1f : 1f / texelsPerUnit;
        float cursorX = 0f;
        char prevChar = '\0';

        for (int i = 0; i < lineText.Length; i++)
        {
            char c = lineText[i];

            if (c == '\t')
            {
                cursorX += scaledTab + scaledLetterSpacing;
                prevChar = '\t';
                continue;
            }

            if (c == ' ')
            {
                cursorX += scaledSpace + scaledLetterSpacing;
                prevChar = ' ';
                continue;
            }

            if (atlas.TryGetGlyph(c, out FontGlyph glyph))
            {
                float kerning = prevChar != '\0' ? atlas.GetKerning(prevChar, c) : 0f;
                cursorX += kerning * scale;

                Vector2 glyphPos = new(
                    startX + cursorX + (glyph.XOffset * scale),
                    lineY + (glyph.YOffset * scale));
                // Start every glyph on a whole screen pixel so vertical stems stay crisp across scales.
                glyphPos = texelsPerUnit == 1f
                    ? new Vector2(MathF.Round(glyphPos.X), MathF.Round(glyphPos.Y))
                    : new Vector2(
                        MathF.Round(glyphPos.X * texelsPerUnit) * invTexelsPerUnit,
                        MathF.Round(glyphPos.Y * texelsPerUnit) * invTexelsPerUnit);

                if (layer == GlyphLayer.Face)
                {
                    spriteBatch.Draw(atlas.Texture, glyphPos, glyph.Bounds, color, 0f, Vector2.Zero, scaleVector, footY);
                }
                else if (glyph.Edge.Width > 0f)
                {
                    // Placed from the rounded face, never rounded by itself, so the edge stays centred.
                    Vector2 margin = new(glyph.Edge.Width - glyph.Bounds.Width, glyph.Edge.Height - glyph.Bounds.Height);
                    spriteBatch.Draw(atlas.Texture, glyphPos - (margin * 0.5f * scaleVector), glyph.Edge, color, 0f, Vector2.Zero, scaleVector, footY);
                }

                cursorX += (glyph.XAdvance * scale) + scaledLetterSpacing;
                prevChar = c;
            }
            else
            {
                cursorX += scaledSpace + scaledLetterSpacing;
                prevChar = c;
            }
        }
    }
}
