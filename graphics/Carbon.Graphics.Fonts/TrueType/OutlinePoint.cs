// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Graphics.Fonts.TrueType;

/// <summary>One point of a glyph contour in font units; a point off the curve is a quadratic control point.</summary>
internal readonly record struct OutlinePoint(Vector2 Position, bool OnCurve);
