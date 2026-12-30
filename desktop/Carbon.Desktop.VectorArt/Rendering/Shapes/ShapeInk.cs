// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.VectorArt.Rendering.Shapes;

/// <summary>The colours one shape is painted in.</summary>
/// <param name="Fill">Fill, or stroke of a line or ring.</param>
/// <param name="Outline">Outline; transparent when the shape has none.</param>
/// <param name="Flat">Whether the fill is one solid colour, never banded.</param>
internal readonly record struct ShapeInk(ColorRgba Fill, ColorRgba Outline, bool Flat);
