// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Water;

/// <summary>One ring a body sends over the water.</summary>
/// <param name="Spread">How far it has run, 0 to 1.</param>
/// <param name="Alpha">Its opacity, 0 to 1.</param>
internal readonly record struct BodyRing(float Spread, float Alpha);
