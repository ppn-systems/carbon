// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Actors.Badges;

/// <summary>The square the deaths, arrivals and phases are made of: one quad on the art pixel grid.</summary>
internal static class CellSquare
{
    /// <summary>Draws a square of about <paramref name="width"/> by <paramref name="height"/> units around a point.</summary>
    public static void Draw(GeometryBatch batch, Vector2 centre, float width, float height, ColorRgba colour, float pixel) =>
        WildPixels.Box(batch, centre, WildPixels.Length(width, pixel), WildPixels.Length(height, pixel), colour, pixel);
}
