// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Rendering.Water;

/// <summary>One bubble of a diver's breath.</summary>
/// <param name="Offset">Where it is from the mouth, in world units.</param>
/// <param name="Cells">Its side in art pixels.</param>
/// <param name="Alpha">Its opacity, 0 to 1.</param>
internal readonly record struct Bubble(Vector2 Offset, int Cells, float Alpha);
