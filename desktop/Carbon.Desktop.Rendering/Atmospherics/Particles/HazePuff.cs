// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Rendering.Atmospherics.Particles;

/// <summary>One soft patch of haze.</summary>
/// <param name="Center">World position.</param>
/// <param name="Radius">Half width and half height.</param>
/// <param name="Alpha">Opacity at the centre; the edge is clear.</param>
internal readonly record struct HazePuff(Vector2 Center, Vector2 Radius, byte Alpha);
