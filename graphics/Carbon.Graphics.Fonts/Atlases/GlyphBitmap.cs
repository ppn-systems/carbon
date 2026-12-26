// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Graphics.Fonts.Atlases;

/// <summary>
/// The coverage bitmap and the metrics of one glyph, in texels, before it goes into an atlas.
/// </summary>
/// <param name="CodePoint">Unicode code point.</param>
/// <param name="Width">Bitmap width, zero for a glyph with nothing to show.</param>
/// <param name="Height">Bitmap height.</param>
/// <param name="XOffset">Horizontal offset from the pen to the left edge of the bitmap.</param>
/// <param name="YOffset">Vertical offset from the top of the line to the top edge of the bitmap.</param>
/// <param name="XAdvance">How far the pen moves past the glyph.</param>
/// <param name="Coverage">Coverage of each texel, row by row from the top.</param>
public readonly record struct GlyphBitmap(
    int CodePoint,
    int Width,
    int Height,
    float XOffset,
    float YOffset,
    float XAdvance,
    ReadOnlyMemory<byte> Coverage);
