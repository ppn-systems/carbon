// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Graphics.Fonts.TrueType;

/// <summary>
/// Rasterized glyph metadata produced by <see cref="TrueTypeFontLoader"/> prior to GPU upload.
/// </summary>
/// <param name="CodePoint">Unicode code point.</param>
/// <param name="Bounds">Atlas texture rectangle in pixels.</param>
/// <param name="XOffset">Horizontal bearing offset in pixels.</param>
/// <param name="YOffset">Vertical bearing offset relative to line top in pixels.</param>
/// <param name="XAdvance">Horizontal cursor advance in pixels.</param>
public readonly record struct RasterizedGlyphInfo(
    int CodePoint,
    RectangleF Bounds,
    float XOffset,
    float YOffset,
    float XAdvance);
