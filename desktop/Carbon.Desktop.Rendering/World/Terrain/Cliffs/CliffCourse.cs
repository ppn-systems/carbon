// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.World.Terrain.Shores;

namespace Carbon.Desktop.Rendering.World.Terrain.Cliffs;

/// <summary>
/// Stones laid end to end along a line of the world, 4 to 8 art pixels long (3 to 7 of them stone, one shade). They lie on a grid of the world, so a course
/// drawn tile by tile stays whole across tiles and chunks.
/// </summary>
internal static class CliffCourse
{
    /// <summary>The mean length of a stone.</summary>
    public const float Pitch = 7f * ArtPixels.Size;

    /// <summary>The first stone that can reach <paramref name="from"/>.</summary>
    public static int First(float from) => (int)MathF.Floor(from / Pitch) - 1;

    /// <summary>Where stone <paramref name="k"/> of a line starts, a pixel either side of its place on the grid.</summary>
    public static float Start(int k, int line, uint salt) =>
        (k * Pitch) + (((int)(CliffHash.Of(k, line, salt) % 3u) - 1) * ArtPixels.Size);
}
