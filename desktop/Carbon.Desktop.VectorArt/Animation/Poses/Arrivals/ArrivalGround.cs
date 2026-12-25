// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.VectorArt.Animation.Poses.Arrivals;

/// <summary>The tile a monster comes out of or onto.</summary>
/// <param name="Colour">Its ground colour.</param>
/// <param name="IsWater">Whether it is water, which throws drops and foam instead of clods.</param>
public readonly record struct ArrivalGround(ColorRgba Colour, bool IsWater);
