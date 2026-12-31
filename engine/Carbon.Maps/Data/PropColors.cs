// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Data;

/// <summary>The two colors a prop is drawn with, as RGBA.</summary>
/// <param name="Primary">The color of most of it.</param>
/// <param name="Secondary">The color of its shade and details.</param>
public readonly record struct PropColors(uint Primary, uint Secondary);
