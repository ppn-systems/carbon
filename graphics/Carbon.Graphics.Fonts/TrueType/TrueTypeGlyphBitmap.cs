// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Graphics.Fonts.TrueType;

/// <summary>
/// Intermediate alpha-coverage bitmap and metrics for a single rasterized TrueType glyph prior to atlas packing.
/// </summary>
internal readonly record struct TrueTypeGlyphBitmap(
    int CodePoint,
    int Width,
    int Height,
    float XOffset,
    float YOffset,
    float XAdvance,
    byte[] Alpha);
