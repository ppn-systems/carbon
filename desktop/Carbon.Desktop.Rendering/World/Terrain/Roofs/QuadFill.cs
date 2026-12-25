// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs;

/// <summary>One flat quad of a house, by its corner and size.</summary>
internal static class QuadFill
{
    public static void Fill(this GeometryBatch batch, float x, float y, float width, float height, ColorRgba color) =>
        batch.FillRectangle(new RectangleF(x, y, width, height), color);
}
