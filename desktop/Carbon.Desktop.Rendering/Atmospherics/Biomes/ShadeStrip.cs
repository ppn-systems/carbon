// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Atmospherics.Biomes;

/// <summary>A strip of the shade under a crown: how far it reaches from the trunk, in cells.</summary>
/// <param name="Left">Cells west of the middle.</param>
/// <param name="Right">Cells east of the middle.</param>
internal readonly record struct ShadeStrip(int Left, int Right);
