// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs;

/// <summary>Draws a thing of a house, one quad a rectangle.</summary>
internal static class HouseThingPainter
{
    /// <summary>
    /// Draws <paramref name="thing"/> with the upper left corner of its box at (<paramref name="x"/>,
    /// <paramref name="y"/>) and returns how many quads it took; with no batch it only counts them.
    /// </summary>
    public static int Draw(GeometryBatch? batch, CompiledHouseArt thing, float x, float y, float alpha)
    {
        if (batch is not null)
        {
            foreach (CompiledVectorShape shape in thing.Shapes)
            {
                batch.Fill(x + shape.P0.X, y + shape.P0.Y, shape.P1.X, shape.P1.Y, shape.Color.WithAlphaFactor(alpha));
            }
        }

        return thing.Shapes.Length;
    }
}
