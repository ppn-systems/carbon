// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Graphics.Fonts.TrueType;

/// <summary>The box a glyph states for itself in the <c>glyf</c> table, in font units.</summary>
internal readonly record struct GlyphBounds(short XMin, short YMin, short XMax, short YMax);
