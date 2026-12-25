// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Arenas;

/// <summary>
/// The art pixel a stake or a flag is built from: the world's own, but no coarser than at play zoom, so the thing keeps its
/// size in the world when the camera stands far out.
/// </summary>
internal static class PropPixel
{
    private const float Coarsest = 1.5f;

    public static float Of(GeometryBatch batch) => MathF.Min(PixelGround.Pixel(batch), Coarsest);
}
