// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.VectorArt.Animation.Poses.Arrivals;

/// <summary>One square of an arrival, from the ground point it happens at.</summary>
/// <param name="Offset">Its centre from that point.</param>
/// <param name="Width">Width in world units.</param>
/// <param name="Height">Height in world units.</param>
/// <param name="Colour">Its colour, alpha included.</param>
/// <param name="Layer">What it lies over and under.</param>
public readonly record struct ArrivalCell(Vector2 Offset, float Width, float Height, ColorRgba Colour, ArrivalLayer Layer);
