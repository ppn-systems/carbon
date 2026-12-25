// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Structures;

internal static partial class SmartStructureBaker
{
    /// <summary>
    /// Returns whether a door at (<paramref name="wtx"/>, <paramref name="wty"/>) renders vertically
    /// (connecting North–South walls) rather than horizontally (connecting East–West walls).
    /// </summary>
    public static bool IsVerticalDoor(ChunkWorld2D world, int wtx, int wty, StructureRotation rotation)
    {
        bool hasN = StructureNeighbours.IsWallLikeBuildingOrSite(world, wtx, wty - 1);
        bool hasS = StructureNeighbours.IsWallLikeBuildingOrSite(world, wtx, wty + 1);
        bool hasE = StructureNeighbours.IsWallLikeBuildingOrSite(world, wtx + 1, wty);
        bool hasW = StructureNeighbours.IsWallLikeBuildingOrSite(world, wtx - 1, wty);

        bool hasNS = hasN && hasS;
        bool hasEW = hasE && hasW;
        if (hasNS && !hasEW)
        {
            return true;
        }

        if (hasEW && !hasNS)
        {
            return false;
        }

        if ((hasN || hasS) && !(hasE || hasW))
        {
            return true;
        }

        if ((hasE || hasW) && !(hasN || hasS))
        {
            return false;
        }

        return rotation is StructureRotation.East or StructureRotation.West;
    }

    /// <summary>Draws a live door ghost preview (auto-oriented + <c>[R]</c> rotatable) onto <paramref name="batch"/>.</summary>
    public static void DrawDoorPreview(
        GeometryBatch batch,
        ChunkWorld2D world,
        StructureKind doorType,
        int tileX,
        int tileY,
        StructureRotation rotation,
        float tileSize,
        bool isOpen,
        byte alpha)
    {
        StructureSurface target = new(null, batch, alpha);
        bool vertical = IsVerticalDoor(world, tileX, tileY, rotation);
        bool hasN = StructureNeighbours.IsWallLikeBuildingOrSite(world, tileX, tileY - 1);
        bool hasS = StructureNeighbours.IsWallLikeBuildingOrSite(world, tileX, tileY + 1);
        bool hasE = StructureNeighbours.IsWallLikeBuildingOrSite(world, tileX + 1, tileY);
        bool hasW = StructureNeighbours.IsWallLikeBuildingOrSite(world, tileX - 1, tileY);
        DrawDoorGeometry(in target, tileX * tileSize, tileY * tileSize, tileSize, doorType, vertical, isOpen, rotation, hasN, hasE, hasS, hasW);
    }

    /// <summary>Bakes a context-aware, rotation-aware 2.5D doorway (closed or swung open) into <paramref name="builder"/>.</summary>
    public static void BakeDoor(
        ChunkMeshBuilder builder,
        int wtx,
        int wty,
        float x,
        float y,
        in StructureTile structure,
        StructureRotation rotation,
        ChunkWorld2D world,
        float s)
    {
        StructureSurface t = new(builder, null, 255);
        bool vertical = IsVerticalDoor(world, wtx, wty, rotation);
        bool isOpen = structure.DoorState != DoorState.Closed;
        bool hasN = StructureNeighbours.IsWallLikeBuildingOrSite(world, wtx, wty - 1);
        bool hasS = StructureNeighbours.IsWallLikeBuildingOrSite(world, wtx, wty + 1);
        bool hasE = StructureNeighbours.IsWallLikeBuildingOrSite(world, wtx + 1, wty);
        bool hasW = StructureNeighbours.IsWallLikeBuildingOrSite(world, wtx - 1, wty);

        DrawDoorGeometry(in t, x, y, s, structure.Type, vertical, isOpen, rotation, hasN, hasE, hasS, hasW);
    }

    private static void DrawDoorGeometry(
        in StructureSurface t,
        float x,
        float y,
        float s,
        StructureKind doorType,
        bool vertical,
        bool isOpen,
        StructureRotation rotation,
        bool hasN,
        bool hasE,
        bool hasS,
        bool hasW)
    {
        float u = s / 32f;
        (ColorRgba jamb, ColorRgba jambHi, ColorRgba panel, ColorRgba panelDark, ColorRgba strap, ColorRgba handle, ColorRgba sill) = DoorPalette(doorType);

        if (vertical)
        {
            // North–South wall axis doorway: jambs connect top/bottom seamlessly into N/S walls
            if (isOpen)
            {
                t.Rect(x + (9f * u), y + (4f * u), 14f * u, 24f * u, sill);
                t.Rect(x + (10f * u), y + (2f * u), 12f * u, 4f * u, jamb);
                t.Rect(x + (10f * u), y + (26f * u), 12f * u, 4f * u, jamb);
                if (hasN)
                {
                    t.Rect(x, y, s, 4f * u, jamb);
                }

                if (hasS)
                {
                    t.Rect(x, y + (28f * u), s, 4f * u, jamb);
                }

                // Door leaf swung open horizontally (West or East based on rotation)
                bool swingWest = rotation == StructureRotation.West;
                float leafX = swingWest ? x + (3f * u) : x + (10f * u);
                t.Rect(leafX, y + (5f * u), 19f * u, 6f * u, panel);
                t.Rect(leafX, y + (5f * u), 19f * u, 1.3f * u, jambHi);
                t.Rect(leafX, y + (9.8f * u), 19f * u, 1.3f * u, panelDark);
                t.Rect(x + (12f * u), y + (5f * u), 2.2f * u, 6f * u, strap);
                t.Rect(leafX, y + (11f * u), 19f * u, 2f * u, new ColorRgba(0, 0, 0, 48));
            }
            else
            {
                // Cast shadow East onto floor
                t.Rect(x + (22f * u), y + (4f * u), 4f * u, 24f * u, new ColorRgba(0, 0, 0, 56));
                if (!hasS)
                {
                    t.Rect(x + (8f * u), y + (30f * u), 16f * u, 3f * u, new ColorRgba(0, 0, 0, 48));
                }

                // Sill + top/bottom jamb caps meeting North & South walls seamlessly
                t.Rect(x + (8f * u), y + (4f * u), 16f * u, 24f * u, jamb);
                t.Rect(x, y, s, hasN ? 5f * u : 4f * u, jamb);
                t.Rect(x, y + (27f * u), s, hasS ? 5f * u : 4f * u, jamb);
                if (!hasN)
                {
                    t.Rect(x, y, s, 1.6f * u, jambHi);
                }

                // Thick 2.5D vertical door leaf centered along wall axis
                t.Rect(x + (10f * u), y + (4.5f * u), 12f * u, 23f * u, panel);
                t.Rect(x + (10f * u), y + (4.5f * u), 3f * u, 23f * u, jambHi); // sunlit West top edge
                t.Rect(x + (19.5f * u), y + (4.5f * u), 2.5f * u, 23f * u, panelDark); // shaded East side
                t.Rect(x + (10f * u), y + (15.4f * u), 12f * u, 1.2f * u, panelDark);

                // Hinge straps & latch handle
                t.Rect(x + (11f * u), y + (7.5f * u), 10f * u, 2.2f * u, strap);
                t.Rect(x + (11f * u), y + (22.3f * u), 10f * u, 2.2f * u, strap);
                float handleY = rotation == StructureRotation.West ? y + (9f * u) : y + (19f * u);
                t.Rect(x + (18.5f * u), handleY, 2.5f * u, 2.5f * u, handle);
            }

            return;
        }

        // Horizontal (East–West wall axis) doorway
        if (isOpen)
        {
            t.Rect(x + (4f * u), y + (8f * u), 24f * u, 18f * u, sill);
            t.Rect(x, y, 5f * u, s, jamb);
            t.Rect(x + (27f * u), y, 5f * u, s, jamb);
            t.Rect(x, y, s, 4f * u, jamb);
            if (!hasW && !hasE)
            {
                t.Rect(x, y, s, 1.5f * u, jambHi);
            }

            // Swung-open door leaf tucked neatly inside the doorway frame
            bool flipSouth = rotation == StructureRotation.South;
            float leafX = flipSouth ? x + (22f * u) : x + (4f * u);
            t.Rect(leafX, y + (4f * u), 6.2f * u, 24f * u, panel);
            t.Rect(leafX, y + (4f * u), 1.4f * u, 24f * u, jambHi);
            t.Rect(leafX + (4.8f * u), y + (4f * u), 1.4f * u, 24f * u, panelDark);
            t.Rect(leafX, y + (10f * u), 6.2f * u, 2.2f * u, strap);
            t.Rect(leafX, y + (21f * u), 6.2f * u, 2.2f * u, strap);
        }
        else
        {
            // South drop shadow
            t.Rect(x + (1f * u), y + (31f * u), 30f * u, 4f * u, new ColorRgba(0, 0, 0, 58));

            // Frame lintel + left/right wall-connected jambs
            t.Rect(x, y, s, 6f * u, jamb);
            t.Rect(x, y, s, 1.8f * u, jambHi);
            t.Rect(x, y + (5f * u), 4.5f * u, 27f * u, jamb);
            t.Rect(x + (27.5f * u), y + (5f * u), 4.5f * u, 27f * u, jamb);

            // Recessed door panel
            t.Rect(x + (4.5f * u), y + (6f * u), 23f * u, 23.5f * u, panel);
            t.Rect(x + (4.5f * u), y + (27f * u), 23f * u, 4.5f * u, panelDark);
            t.Rect(x + (10f * u), y + (6f * u), 1.1f * u, 21f * u, panelDark);
            t.Rect(x + (16f * u), y + (6f * u), 1.1f * u, 21f * u, panelDark);
            t.Rect(x + (22f * u), y + (6f * u), 1.1f * u, 21f * u, panelDark);

            // Hinge straps & handle (mirrors side when rotated South)
            bool rightHinge = rotation == StructureRotation.South;
            float strapX = rightHinge ? x + (16f * u) : x + (4.5f * u);
            float handleX = rightHinge ? x + (7.5f * u) : x + (22.5f * u);
            t.Rect(strapX, y + (10f * u), 11.5f * u, 2.4f * u, strap);
            t.Rect(strapX, y + (20.5f * u), 11.5f * u, 2.4f * u, strap);
            t.Rect(handleX, y + (15f * u), 2.8f * u, 2.8f * u, handle);
        }
    }

    private static (ColorRgba Jamb, ColorRgba JambHi, ColorRgba Panel, ColorRgba PanelDark, ColorRgba Strap, ColorRgba Handle, ColorRgba Sill) DoorPalette(StructureKind type)
    {
        if (type == StructureKind.StoneDoor)
        {
            return (
                new ColorRgba(62, 67, 77, 255),
                new ColorRgba(128, 136, 150, 255),
                new ColorRgba(109, 116, 128, 255),
                new ColorRgba(75, 81, 92, 255),
                new ColorRgba(51, 65, 85, 255),
                new ColorRgba(217, 119, 6, 255),
                new ColorRgba(110, 114, 122, 165));
        }

        if (type == StructureKind.MetalDoor)
        {
            return (
                new ColorRgba(55, 65, 81, 255),
                new ColorRgba(156, 163, 175, 255),
                new ColorRgba(107, 114, 128, 255),
                new ColorRgba(68, 76, 90, 255),
                new ColorRgba(31, 41, 55, 255),
                new ColorRgba(251, 191, 36, 255),
                new ColorRgba(75, 85, 99, 170));
        }

        return (
            new ColorRgba(74, 80, 88, 255),
            new ColorRgba(130, 138, 148, 255),
            new ColorRgba(138, 94, 59, 255),
            new ColorRgba(96, 62, 34, 255),
            new ColorRgba(55, 65, 81, 255),
            new ColorRgba(234, 179, 8, 255),
            new ColorRgba(120, 114, 102, 160));
    }
}
