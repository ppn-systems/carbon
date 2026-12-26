// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.VectorArt;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Rendering.World.Structures;

/// <summary>
/// Which drawing of a structure's art shows a piece in a facing: the shapes, the footprint they are authored over and the
/// quarter turns to give them. The baked tile, the placement ghost and the building site all ask here.
/// </summary>
/// <param name="Shapes">The shapes to draw.</param>
/// <param name="TilesWide">The width in tiles the shapes are authored over.</param>
/// <param name="TilesHigh">The height in tiles the shapes are authored over.</param>
/// <param name="Turns">Clockwise quarter turns to give them.</param>
internal readonly record struct StructureDrawing(CompiledVectorShape[] Shapes, int TilesWide, int TilesHigh, int Turns)
{
    /// <summary>Gets whether the drawing reaches beyond its anchor tile or is turned, so that it is placed by footprint.</summary>
    public bool ByFootprint => this.TilesWide > 1 || this.TilesHigh > 1 || this.Turns != 0;

    /// <summary>
    /// The drawing of <paramref name="art"/> for a piece placed with <paramref name="rotation"/>. Multi-tile art and furniture
    /// turn with their record; everything else stands as authored.
    /// </summary>
    public static StructureDrawing Of(CompiledStructureArt art, StructureRotation rotation, StructureCategory category, bool open)
    {
        CompiledVectorShape[] shapes = open && art.OpenShapes.Length > 0 ? art.OpenShapes : art.Shapes;
        int turns = art.IsMultiTile || category == StructureCategory.Furniture ? (int)rotation & 3 : 0;
        return new StructureDrawing(shapes, art.FootprintWidth, art.FootprintHeight, turns);
    }
}
