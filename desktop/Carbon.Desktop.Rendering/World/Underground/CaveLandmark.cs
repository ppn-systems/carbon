// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Underground;

/// <summary>A landmark in the face of a wall.</summary>
/// <param name="Kind">Which of the four.</param>
/// <param name="TileX">Its westmost rock tile.</param>
/// <param name="TileY">The row of rock whose face it is in.</param>
/// <param name="Width">How many tiles it spans.</param>
internal readonly record struct CaveLandmark(CaveLandmarkKind Kind, int TileX, int TileY, int Width);
