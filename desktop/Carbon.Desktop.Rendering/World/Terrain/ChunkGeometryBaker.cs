// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using static Carbon.Desktop.Rendering.World.Terrain.ChunkTerrainRenderer;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Desktop.Rendering.World.Structures;

namespace Carbon.Desktop.Rendering.World.Terrain;

/// <summary>
/// Bakes the static geometry of one terrain chunk (ground, decals, cliffs, ramps, structures, player bridges) into a
/// <see cref="ChunkMeshBuilder"/>. Pure CPU work with no GPU calls, so it runs headless in tests. Owns its scratch
/// buffers, so two renderers never share bake state (audit TS-11). Not thread-safe: one bake at a time per instance.
/// </summary>
internal sealed partial class ChunkGeometryBaker : CliffBaker.ISurroundings
{
    private readonly CliffBaker _cliffs;

    /// <summary>Initializes a new instance of the <see cref="ChunkGeometryBaker"/> class.</summary>
    public ChunkGeometryBaker() => _cliffs = new CliffBaker(this, _waterfalls);

    ref readonly MapTile CliffBaker.ISurroundings.TileAt(int lx, int ly) => ref this.BakeTile(lx, ly);

    ColorRgba CliffBaker.ISurroundings.CornerColorAt(int cx, int cy, in MapTile tile, IVectorArtLibrary? art) => this.CornerColor(cx, cy, in tile, art);

    // Waterfall edges and ripple spots found while baking the current chunk.
    private readonly List<WaterfallEdge> _waterfalls = new();
    private readonly List<RippleSpot> _ripples = new();

    /// <summary>Gets the waterfall edges found by the last <see cref="Bake"/>.</summary>
    public IReadOnlyList<WaterfallEdge> Waterfalls => _waterfalls;

    /// <summary>Gets the ripple spots found by the last <see cref="Bake"/>.</summary>
    public IReadOnlyList<RippleSpot> Ripples => _ripples;

    private static void BakeTileFloors(
        ChunkMeshBuilder builder,
        int wtx,
        int wty,
        float x,
        float y,
        ChunkWorld2D world,
        float tileSize)
    {
        if (!world.Buildings.TryGetStructure(wtx, wty, out StructureTile structure))
        {
            return;
        }

        if (structure.Category == StructureCategory.Floor)
        {
            SmartStructureBaker.BakeFloor(builder, wtx, wty, x, y, structure.Type, world, tileSize);
        }
        else if (world.Construction.TryGetRecord(wtx, wty, out StructureRecord record) && record.FloorBeneath != StructureKind.None)
        {
            SmartStructureBaker.BakeFloor(builder, wtx, wty, x, y, record.FloorBeneath, world, tileSize);
        }
    }

    private static void BakeTileStructures(
        ChunkMeshBuilder builder,
        int wtx,
        int wty,
        float x,
        float y,
        ChunkWorld2D world,
        float tileSize,
        IVectorArtLibrary? art)
    {
        if (!world.Buildings.TryGetStructure(wtx, wty, out StructureTile structure))
        {
            return;
        }

        float s = tileSize;
        bool hasRecord = world.Construction.TryGetRecord(wtx, wty, out StructureRecord record);

        if (structure.Type == StructureKind.AirshipBalloon)
        {
            // AirshipBalloon is drawn dynamically on the top foreground layer by AirshipBalloonRenderer;
            // any floor beneath it is already baked in BakeTileFloors via record.FloorBeneath.
            return;
        }

        switch (structure.Category)
        {
            case StructureCategory.Floor:
                // Already baked in BakeTileFloors before walls and furniture.
                break;

            case StructureCategory.Wall:
                SmartStructureBaker.BakeWall(builder, wtx, wty, x, y, structure.Type, world, s);
                break;

            case StructureCategory.Door:
                SmartStructureBaker.BakeDoor(builder, wtx, wty, x, y, in structure, hasRecord ? record.Rotation : StructureRotation.North, world, s);
                break;

            case StructureCategory.Pillar:
            case StructureCategory.Station:
            case StructureCategory.Furniture:
            case StructureCategory.None:
            default:
                // Multi-tile art is drawn once, at its anchor, and so is its shade.
                bool isAnchor = !hasRecord || (record.AnchorOffsetX == 0 && record.AnchorOffsetY == 0);
                if (isAnchor && !structure.IsDestroyed && SmartStructureBaker.Stands(structure))
                {
                    (int wide, int high) = Footprint(art, in structure, hasRecord ? (int)record.Rotation : 0);
                    SmartStructureBaker.BakeContactShade(builder, x, y, s, wide, high);
                }

                if (structure.Type == StructureKind.WoodChest && !structure.IsDestroyed)
                {
                    ChestPair pair = ChestPairing.Resolve(world.Buildings, wtx, wty);
                    if (pair.IsDouble)
                    {
                        SmartStructureBaker.BakeDoubleChestHalf(builder, x, y, s, pair.RequestedHalf);
                        break;
                    }
                }

                if (art is not null && art.TryGetStructure((byte)structure.Type, out CompiledStructureArt? structArt))
                {
                    ReadOnlySpan<CompiledVectorShape> shapes = structure.DoorState == DoorState.Open && structArt.OpenShapes.Length > 0
                        ? structArt.OpenShapes
                        : structArt.Shapes;
                    if (structArt.IsMultiTile)
                    {
                        // Multi-tile art (beds, workbenches, market stalls) is drawn once across the footprint, at its anchor.
                        if (isAnchor)
                        {
                            VectorMeshBaker.StampFootprintShapes(builder, shapes, x, y, s, structArt.FootprintWidth, structArt.FootprintHeight, hasRecord ? (int)record.Rotation : 0);
                        }
                    }
                    else if (hasRecord && record.Rotation != StructureRotation.North && structure.Category == StructureCategory.Furniture)
                    {
                        VectorMeshBaker.StampFootprintShapes(builder, shapes, x, y, s, 1, 1, (int)record.Rotation);
                    }
                    else
                    {
                        VectorMeshBaker.StampTileShapes(builder, shapes, x, y, s);
                    }
                }
                else
                {
                    ColorRgba fallbackCol = structure.Category switch
                    {
                        StructureCategory.Floor => new ColorRgba(150, 130, 100, 255),
                        StructureCategory.Wall => new ColorRgba(120, 115, 110, 255),
                        StructureCategory.Door => new ColorRgba(135, 95, 60, 255),
                        StructureCategory.Pillar => new ColorRgba(120, 125, 135, 255),
                        StructureCategory.Station => new ColorRgba(72, 82, 98, 255),
                        StructureCategory.Furniture => new ColorRgba(140, 100, 70, 255),
                        StructureCategory.None or _ => default,
                    };
                    if (fallbackCol.A > 0)
                    {
                        builder.AddRectangle(new RectangleF(x + 1f, y + 1f, s - 2f, s - 2f), fallbackCol);
                    }
                }

                break;
        }

        if (world.Buildings.IsRoofedAt(wtx, wty))
        {
            builder.AddRectangle(new RectangleF(x, y, s, s), new ColorRgba(20, 30, 45, 35));
        }
    }

    // Tiles the drawn art covers, as turned: (1, 1) without multi-tile art.
    private static (int Wide, int High) Footprint(IVectorArtLibrary? art, in StructureTile structure, int turns)
    {
        if (art is null || !art.TryGetStructure((byte)structure.Type, out CompiledStructureArt? structArt) || !structArt.IsMultiTile)
        {
            return (1, 1);
        }

        return (turns & 1) == 0
            ? (structArt.FootprintWidth, structArt.FootprintHeight)
            : (structArt.FootprintHeight, structArt.FootprintWidth);
    }
}
