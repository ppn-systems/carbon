// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Graphics.Fonts.TrueType;

/// <summary>One straight, non-horizontal piece of a flattened contour, in font units.</summary>
internal readonly record struct OutlineEdge(Vector2 A, Vector2 B);
