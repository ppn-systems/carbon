// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.World.Terrain.Cliffs;
using Carbon.Desktop.Rendering.World.Terrain.Shores.Edges;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Procedural;

namespace Carbon.Desktop.Rendering.World.Terrain.Shores.Painters;

/// <summary>Paints what stands on the edges a cell owns, as its style's table says.</summary>
internal static class ShoreDecorPainter
{
    public static void Paint(
        ChunkMeshBuilder builder, ShoreEdges edges, int lx, int ly, in CellRect cell, IVectorArtLibrary? art)
    {
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                System.ReadOnlySpan<ShoreEdgeRecord> found = edges.Of(lx + dx, ly + dy, out int first);
                for (int i = 0; i < found.Length; i++)
                {
                    ref readonly ShoreEdgeRecord record = ref found[i];
                    if ((record.LandX == lx && record.LandY == ly) || record.IsAcross(lx, ly))
                    {
                        PaintEdge(builder, edges.Line(first + i), in record, in cell, art);
                    }
                }
            }
        }
    }

    private static void PaintEdge(
        ChunkMeshBuilder builder, System.ReadOnlySpan<sbyte> line, in ShoreEdgeRecord record, in CellRect cell, IVectorArtLibrary? art)
    {
        ShoreDecor decor = record.Style.Decor;
        if (decor == ShoreDecor.None)
        {
            return;
        }

        GroundEdge edge = record.Edge;
        ShoreBrush brush = new(builder, in cell, in edge, line);
        if ((decor & ShoreDecor.Turf) != 0)
        {
            TurfPainter.Paint(in brush, in record);
        }

        if ((decor & ShoreDecor.Puddles) != 0)
        {
            MarshPainter.Puddles(in brush, in record);
        }

        if ((decor & ShoreDecor.Scum) != 0)
        {
            MarshPainter.Scum(in brush, in record);
        }

        if ((decor & ShoreDecor.Reeds) != 0)
        {
            ReedPainter.Paint(builder, in brush, in record);
        }

        if ((decor & ShoreDecor.Ice) != 0)
        {
            IcePainter.Paint(in brush, in record);
        }

        if ((decor & ShoreDecor.Basalt) != 0)
        {
            BasaltPainter.Paint(in brush, in record);
        }

        if ((decor & ShoreDecor.Stones) != 0)
        {
            CliffRock rock = CliffRock.For(record.Biome, art);
            RockShorePainter.Paint(in brush, in record, in rock);
        }
    }
}
