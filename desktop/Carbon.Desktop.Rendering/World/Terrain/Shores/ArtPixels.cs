// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.World.Terrain.Shores;

/// <summary>
/// The grid of art pixels fixed to the world that shores and seams are drawn on: 1.5 world units a pixel, whatever the
/// window size. A tile is no whole number of them, so a pixel that crosses the edge of a cell is cut there.
/// </summary>
internal static class ArtPixels
{
    /// <summary>World units of one art pixel.</summary>
    public const float Size = 1.5f;

    /// <summary>Gets the pixel a world coordinate lies in.</summary>
    public static int At(float world) => (int)MathF.Floor(world / Size);

    /// <summary>Gets the pixel border nearest a world coordinate, in world units.</summary>
    public static float Snap(float world) => MathF.Round(world / Size) * Size;
}
