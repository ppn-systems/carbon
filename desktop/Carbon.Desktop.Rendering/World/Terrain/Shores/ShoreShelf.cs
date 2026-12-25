// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Terrain.Shores;

/// <summary>The sandy turquoise that shallow water is lifted towards by a shore.</summary>
internal static class ShoreShelf
{
    /// <summary>The colour, 0..255 per channel.</summary>
    public static readonly Vector3 Color = new(150f, 206f, 204f);

    /// <summary>The colour as a vertex colour.</summary>
    public static readonly ColorRgba Rgba = TerrainSurface.ToColor(Color);
}
