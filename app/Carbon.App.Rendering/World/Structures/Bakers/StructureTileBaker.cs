// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.World.Construction;
using Carbon.App.Rendering.Common;
using Carbon.App.VectorArt;
using Carbon.App.VectorArt.Compiled;
using Carbon.App.VectorArt.Rendering;
using Carbon.Contracts.Maps.Building;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;

namespace Carbon.App.Rendering.World.Structures.Bakers;

/// <summary>
/// The entry to the structure bakers: it looks at what a tile holds and calls the baker of its kind. Floors are baked in a
/// pass of their own, before everything that stands on them.
/// </summary>
internal static class StructureTileBaker
{
    /// <summary>
    /// Bakes the floor of one tile: its own, or the one beneath what stands on it, and returns which floor that is;
    /// <see cref="StructureKind.None"/> where none shows.
    /// </summary>
    public static StructureKind BakeFloors(
        ChunkMeshBuilder builder,
        int wtx,
        int wty,
        float x,
        float y,
        ChunkWorld2D world,
        float tileSize)
    {
        OutpostGroundBaker.Bake(builder, wtx, wty, x, y, world, tileSize);
        RuinFloorBaker.Bake(builder, wtx, wty, world, tileSize);
        if (!world.Buildings.TryGetStructure(wtx, wty, out StructureTile structure))
        {
            return StructureKind.None;
        }

        StructureKind laid = FloorOf(world, wtx, wty, in structure);
        if (laid != StructureKind.None)
        {
            FloorBaker.Bake(builder, wtx, wty, x, y, laid, world, tileSize);
        }

        if (FloorSitesUnderPieces.StageAt(world, wtx, wty) is var stage and not ConstructionStage.None)
        {
            UnderFloorSiteBaker.Bake(builder, x, y, tileSize, stage);
        }

        return laid;
    }

    // The floor of a tile that holds something: the floor itself, the one recorded beneath, or the one a door or a post
    // takes from what lies beside it.
    private static StructureKind FloorOf(ChunkWorld2D world, int wtx, int wty, in StructureTile structure)
    {
        if (structure.Category == StructureCategory.Floor)
        {
            return structure.Type;
        }

        if (world.Records.TryGetRecord(wtx, wty, out StructureRecord record) && record.FloorBeneath != StructureKind.None)
        {
            return record.FloorBeneath;
        }

        StructureKind floor = StructureKind.None;
        if (structure.Category == StructureCategory.Door)
        {
            _ = TryGetRoomFloor(world, wtx, wty, out floor);
        }
        else if (structure.Category == StructureCategory.Pillar)
        {
            _ = TryGetFloorAround(world, wtx, wty, out floor);
        }

        return floor;
    }

    // A post with nothing recorded beneath it stands on the floor that lies beside it on two sides or more, the floor of
    // most sides winning; else on the ground.
    private static bool TryGetFloorAround(ChunkWorld2D world, int wtx, int wty, out StructureKind floor)
    {
        Span<StructureKind> beside = stackalloc StructureKind[4];
        int sides = 0;
        foreach ((int dx, int dy) in (ReadOnlySpan<(int, int)>)[(0, -1), (-1, 0), (1, 0), (0, 1)])
        {
            if (TryGetFloorAt(world, wtx + dx, wty + dy, out StructureKind kind))
            {
                beside[sides++] = kind;
            }
        }

        floor = StructureKind.None;
        int most = 0;
        for (int i = 0; sides >= 2 && i < sides; i++)
        {
            int count = beside[..sides].Count(beside[i]);
            if (count > most)
            {
                (floor, most) = (beside[i], count);
            }
        }

        return floor != StructureKind.None;
    }

    // The floor of a tile: the floor itself, or the one recorded beneath what stands on it. A wall or a door has none to
    // be seen.
    private static bool TryGetFloorAt(ChunkWorld2D world, int tx, int ty, out StructureKind floor)
    {
        floor = StructureKind.None;
        if (!world.Buildings.TryGetStructure(tx, ty, out StructureTile stands))
        {
            return false;
        }

        if (stands.Category == StructureCategory.Floor)
        {
            floor = stands.Type;
        }
        else if (stands.Category is not (StructureCategory.Wall or StructureCategory.Door)
            && world.Records.TryGetRecord(tx, ty, out StructureRecord record))
        {
            floor = record.FloorBeneath;
        }

        return floor != StructureKind.None;
    }

    // A door with nothing recorded beneath it stands on the floor of the room it opens into: the roofed tile beside it that
    // has one. A house's front door faces south, so its room is looked for to the north first.
    private static bool TryGetRoomFloor(ChunkWorld2D world, int wtx, int wty, out StructureKind floor)
    {
        foreach ((int dx, int dy) in (ReadOnlySpan<(int, int)>)[(0, -1), (-1, 0), (1, 0), (0, 1)])
        {
            int tx = wtx + dx;
            int ty = wty + dy;
            if (world.Buildings.Roofs.IsRoofedAt(tx, ty) && TryGetFloorAt(world, tx, ty, out floor))
            {
                return true;
            }
        }

        floor = StructureKind.None;
        return false;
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
        bool hasRecord = world.Records.TryGetRecord(wtx, wty, out StructureRecord record);

        // What lies on the bed of the sea is drawn by SeaPlaceRenderer, under the water.
        if (structure.Type is StructureKind.Shipwreck or StructureKind.SunkenTemple or StructureKind.SeaChest)
        {
            return;
        }

        if (structure.Type == StructureKind.AirshipBalloon)
        {
            // AirshipBalloon is drawn dynamically on the top foreground layer by AirshipBalloonRenderer;
            // any floor beneath it is already baked in BakeFloors via record.FloorBeneath.
            return;
        }

        // Below, the walls and carved stones of a ruin are built by code; the broken tower and the altar of the surface keep
        // their pictures.
        if (structure.Type == StructureKind.RuinedWall && !structure.IsDestroyed && RuinSpot.TryFind(world, wtx, wty, out RuinSpot ruin))
        {
            RuinWallBaker.Bake(builder, wtx, wty, x, y, world, ruin.Stones, s);
            return;
        }

        if (structure.Type == StructureKind.RunedStone && !structure.IsDestroyed && RuinSpot.TryFind(world, wtx, wty, out RuinSpot carved))
        {
            RuinStoneBaker.Bake(builder, wtx, wty, x, y, carved.Stones, s);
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
                CompiledStructureArt? structArt = null;
                _ = art?.TryGetStructure((byte)structure.Type, out structArt);
                StructureDrawing drawing = structArt is null
                    ? new StructureDrawing([], 1, 1, 0)
                    : StructureDrawing.Of(structArt, hasRecord ? record.Rotation : StructureRotation.North, structure.Category, structure.DoorState == DoorState.Open);
                ChestPair pair = structure.Type == StructureKind.WoodChest && !structure.IsDestroyed
                    ? ChestPairing.Resolve(world.Buildings, wtx, wty)
                    : default;

                SprinklerBedBaker.Bake(builder, wtx, wty, x, y, world, s, art);
                if (isAnchor && !structure.IsDestroyed && StructureNeighbours.Stands(structure))
                {
                    ContactShadeBaker.Foot foot = structArt is null
                        ? ContactShadeBaker.Whole(x, y, s, 1, 1)
                        : ContactShadeBaker.FootOf(drawing.Shapes, x, y, s, drawing.TilesWide, drawing.TilesHigh, drawing.Turns);
                    if (pair.IsDouble)
                    {
                        foot = JoinedToTwin(in foot, pair.RequestedHalf, x, s);
                    }

                    ContactShadeBaker.Bake(builder, in foot, s);
                }

                if (pair.IsDouble)
                {
                    DoubleChestBaker.BakeHalf(builder, x, y, s, pair.RequestedHalf);
                    break;
                }

                if (structArt is null || (!isAnchor && structArt.IsMultiTile))
                {
                    break;
                }

                // Cloth hangs still under a roof and in a cave.
                bool inWind = !world.Buildings.Roofs.IsRoofedAt(wtx, wty) && !BiomeLand.IsUnderground(world.Ground.PeekTile(wtx, wty).Biome);
                if (drawing.ByFootprint)
                {
                    VectorMeshBaker.StampFootprintShapes(
                        builder, drawing.Shapes, x, y, s, drawing.TilesWide, drawing.TilesHigh, drawing.Turns, inWind);
                }
                else
                {
                    VectorMeshBaker.StampTileShapes(builder, drawing.Shapes, x, y, s, inWind: inWind);
                }

                break;
        }

        // The shade of a roof; none round the foot of a post that holds none, where it would show as a square.
        if (world.Buildings.Roofs.IsRoofedAt(wtx, wty) && !OpenPillar.At(world, wtx, wty))
        {
            builder.AddRectangle(new RectangleF(x, y, s, s), new ColorRgba(20, 30, 45, 35));
        }
    }

    // The two halves of a double chest share one shade: it runs to the edge the halves meet at.
    private static ContactShadeBaker.Foot JoinedToTwin(in ContactShadeBaker.Foot foot, ChestHalfKind half, float x, float s)
    {
        float inset = s / 32f * ArtPixels.Size;
        return half switch
        {
            ChestHalfKind.HorizontalLeft => foot with { Right = x + s + inset },
            ChestHalfKind.HorizontalRight => foot with { Left = x - inset },
            ChestHalfKind.Standalone or ChestHalfKind.VerticalTop or ChestHalfKind.VerticalBottom or _ => foot,
        };
    }
}
