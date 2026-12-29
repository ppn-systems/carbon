// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Fonts.Atlases;

namespace Carbon.Graphics.Fonts.TrueType;

/// <summary>
/// Makes the bitmap and the metrics of one glyph at a pixel size, from its outlines. Not safe to share between threads.
/// </summary>
internal sealed class TrueTypeGlyphRasterizer
{
    private readonly GlyphOutlines _outlines = new();
    private readonly ContourFlattener _flattener = new();
    private readonly GlyphCoverage _coverage = new();

    public GlyphBitmap RasterizeGlyph(
        TrueTypeTableReader face,
        int codePoint,
        int glyphId,
        float pixelSize,
        float baselinePx,
        float spaceAdvance)
    {
        float scale = pixelSize / face.UnitsPerEm;
        float advance = face.ReadAdvanceWidth(glyphId) * scale;
        bool isCombiningMark = UnicodeGlyphRanges.CombiningDiacriticalMarks.Contains(codePoint);
        float finalAdvance = isCombiningMark ? MathF.Max(0f, advance) : MathF.Max(1f, advance);

        ReadOnlySpan<OutlineEdge> edges = default;
        GlyphBounds bounds = default;
        if (codePoint != ' ' && _outlines.TryRead(face, glyphId, out bounds))
        {
            edges = _flattener.Flatten(_outlines.Points, _outlines.ContourEnds);
        }

        if (edges.IsEmpty)
        {
            return new GlyphBitmap(codePoint, 0, 0, 0f, 0f, codePoint == ' ' ? spaceAdvance : finalAdvance, ReadOnlyMemory<byte>.Empty);
        }

        int gx0 = (int)MathF.Floor(bounds.XMin * scale);
        int gx1 = (int)MathF.Ceiling(bounds.XMax * scale);
        int gy0 = (int)MathF.Floor(bounds.YMin * scale);
        int gy1 = (int)MathF.Ceiling(bounds.YMax * scale);
        int gw = Math.Max(1, gx1 - gx0);
        int gh = Math.Max(1, gy1 - gy0);

        byte[] alpha = _coverage.Rasterize(edges, gx0, gy1, gw, gh, scale);
        float xOffset = gx0;
        float yOffset = baselinePx - gy1;
        return new GlyphBitmap(codePoint, gw, gh, xOffset, yOffset, finalAdvance, alpha);
    }
}
