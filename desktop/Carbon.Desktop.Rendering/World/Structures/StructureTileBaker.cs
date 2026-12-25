// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Structures;

/// <summary>
/// The entry to the structure bakers: it looks at what a tile holds and calls the baker of its kind. Floors are baked in a
/// pass of their own, before everything that stands on them.
/// </summary>
internal static class StructureTileBaker
{
    /// <summary>Bakes the floor of one tile: its own, or the one beneath what stands on it.</summary>
    public static void BakeFloors(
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
            FloorBaker.Bake(builder, wtx, wty, x, y, structure.Type, world, tileSize);
        }
        else if (world.Construction.TryGetRecord(wtx, wty, out StructureRecord record) && record.FloorBeneath != StructureKind.None)
        {
            FloorBaker.Bake(builder, wtx, wty, x, y, record.FloorBeneath, world, tileSize);
        }
    }

    /// <summary>Bakes what stands on one tile, after the floors of all tiles.</summary>
    public static void BakeStructures(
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
            // any floor beneath it is already baked in BakeFloors via record.FloorBeneath.
            return;
        }

        switch (structure.Category)
        {
            case StructureCategory.Floor:
                // Already baked in BakeFloors before walls and furniture.
                break;

            case StructureCategory.Wall:
                WallBaker.Bake(builder, wtx, wty, x, y, structure.Type, world, s);
                break;

            case StructureCategory.Door:
                DoorBaker.Bake(builder, wtx, wty, x, y, in structure, hasRecord ? record.Rotation : StructureRotation.North, world, s);
                break;

            case StructureCategory.Pillar:
            case StructureCategory.Station:
            case StructureCategory.Furniture:
            case StructureCategory.None:
            default:
                // Multi-tile art is drawn once, at its anchor, and so is its shade.
                bool isAnchor = !hasRecord || (record.AnchorOffsetX == 0 && record.AnchorOffsetY == 0);
                if (isAnchor && !structure.IsDestroyed && StructureNeighbours.Stands(structure))
                {
                    (int wide, int high) = Footprint(art, in structure, hasRecord ? (int)record.Rotation : 0);
                    ContactShadeBaker.Bake(builder, x, y, s, wide, high);
                }

                if (structure.Type == StructureKind.WoodChest && !structure.IsDestroyed)
                {
                    ChestPair pair = ChestPairing.Resolve(world.Buildings, wtx, wty);
                    if (pair.IsDouble)
                    {
                        DoubleChestBaker.BakeHalf(builder, x, y, s, pair.RequestedHalf);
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
