// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Water;

/// <summary>What the moving parts of the underwater filter are drawn with.</summary>
/// <param name="Time">Animation time in seconds.</param>
/// <param name="ArtPixel">Screen pixels of one art pixel, the grid the bubbles sit on.</param>
/// <param name="Shafts">Whether the shafts of daylight are drawn (not on Low).</param>
/// <param name="Still">Whether the shafts hold still (reduced motion).</param>
internal readonly record struct VeilMotion(float Time, int ArtPixel, bool Shafts, bool Still);
