// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.World.Farming;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Structures.Bakers;

/// <summary>
/// Bakes the ground under a sprinkler that stands in a field, so that it leaves no square of grass in the tilled soil:
/// the furrows of a plot, the wet of the plots it waters and a darker damp patch under its post. Drawn before the
/// sprinkler; the rim of the field is the field's (<see cref="FieldSoil"/>).
/// </summary>
internal static class SprinklerBedBaker
{
    private static readonly ColorRgba s_damp = new(30, 20, 16, 120);

    // Half the width of each row of the damp patch, in art pixels from the top: a hard-edged ellipse 14 by 6.
    private static readonly int[] s_patch = [4, 6, 7, 7, 6, 4];

    /// <summary>Bakes the bed of the tile; a tile with no sprinkler in a field gets none.</summary>
    public static void Bake(ChunkMeshBuilder builder, int wtx, int wty, float x, float y, ChunkWorld2D world, float s, IVectorArtLibrary? art)
    {
        if (!FieldGround.IsBed(world.Buildings, wtx, wty))
        {
            return;
        }

        if (art is not null && art.TryGetStructure((byte)StructureKind.FarmPlot, out CompiledStructureArt? soil))
        {
            VectorMeshBaker.StampTileShapes(builder, soil.Shapes, x, y, s);
        }

        // Wet like the plots around, and as they short of the rim on an open side.
        PlotSides sides = FieldGround.SoilBeside(world.Buildings, wtx, wty);
        float unit = s / 32f;
        float rim = 2f * ArtPixels.Size * unit;
        float west = (sides & PlotSides.West) != 0 ? 0f : rim;
        float north = (sides & PlotSides.North) != 0 ? 0f : rim;
        float east = (sides & PlotSides.East) != 0 ? 0f : rim;
        float south = (sides & PlotSides.South) != 0 ? 0f : rim;
        builder.AddRectangle(new RectangleF(x + west, y + north, s - west - east, s - north - south), FieldSoil.Wet);

        float pixel = ArtPixels.Size * unit;
        float middle = x + (16f * unit);
        float top = y + (22f * unit);
        for (int row = 0; row < s_patch.Length; row++)
        {
            float half = s_patch[row] * pixel;
            builder.AddRectangle(new RectangleF(middle - half, top + (row * pixel), 2f * half, pixel), s_damp);
        }
    }
}
