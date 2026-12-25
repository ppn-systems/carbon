// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.VectorArt.Animation.Poses.Arrivals;

/// <summary>What the player asked to be spared.</summary>
/// <param name="ReduceMotion">No hop and no flying squares: the figure fades in inside a ring.</param>
/// <param name="ReduceFlashes">Flames and cracks do not flicker.</param>
/// <param name="Low">The figure moves and a ring lies on the ground; nothing flies.</param>
public readonly record struct ArrivalStyle(bool ReduceMotion, bool ReduceFlashes, bool Low);
