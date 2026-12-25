// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Farming;

/// <summary>
/// The block the field is built from: about 1.5 world units as whole art pixels, so a plant keeps its size in its tile
/// (two art pixels at 720p, one at 900p and 1080p, both at the default zoom).
/// </summary>
internal static class FieldCell
{
    private const float Size = 1.5f;

    /// <summary>Gets the side of a cell in world units.</summary>
    public static float Of(GeometryBatch batch) => WildPixels.Length(Size, WildPixels.Of(batch));
}
