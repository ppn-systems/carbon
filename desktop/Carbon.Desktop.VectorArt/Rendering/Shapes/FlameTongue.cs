// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.VectorArt.Rendering.Shapes;

/// <summary>One square flame tongue of a rage, in art pixels on the ground line.</summary>
/// <param name="Cluster">Where its cluster stands: -1 left of the feet, 0 behind them, 1 right.</param>
/// <param name="Offset">Left edge from the centre of its cluster.</param>
/// <param name="Width">Width at the foot; the tip is always 1.</param>
/// <param name="Height">Height above the ground.</param>
internal readonly record struct FlameTongue(int Cluster, int Offset, int Width, int Height);
