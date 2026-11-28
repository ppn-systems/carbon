// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World;

/// <summary>
/// Context-aware 2.5D architectural geometry baker for walls, doors, and floors (ADR-047).
/// Eliminates grid seams, draws exposed-edge trim/drop-shadows only where geometry meets open air,
/// varies planks and flagstones deterministically by world coordinate, and renders doors oriented to
/// either East–West or North–South walls (auto-snapped or manually rotated via <c>[R]</c>).
/// </summary>
internal static class SmartStructureBaker
{
    private readonly record struct SurfaceTarget(ChunkMeshBuilder? Mesh, GeometryBatch? Batch, byte Alpha)
    {
        public void Rect(float x, float y, float w, float h, ColorRgba col)
        {
            if (w <= 0f || h <= 0f || col.A == 0)
            {
                return;
            }

            ColorRgba c = this.Alpha == 255
                ? col
                : new ColorRgba(col.R, col.G, col.B, (byte)(col.A * this.Alpha / 255));
            RectangleF rect = new(x, y, w, h);
            if (this.Mesh is not null)
            {
                this.Mesh.AddRectangle(in rect, c);
            }
            else
            {
                this.Batch?.FillRectangle(rect, c);
            }
        }
    }

    /// <summary>
    /// Returns whether a door at (<paramref name="wtx"/>, <paramref name="wty"/>) renders vertically
    /// (connecting North–South walls) rather than horizontally (connecting East–West walls).
    /// </summary>
    public static bool IsVerticalDoor(ChunkWorld2D world, int wtx, int wty, StructureRotation rotation)
    {
        bool hasN = IsWallLikeBuildingOrSite(world, wtx, wty - 1);
        bool hasS = IsWallLikeBuildingOrSite(world, wtx, wty + 1);
        bool hasE = IsWallLikeBuildingOrSite(world, wtx + 1, wty);
        bool hasW = IsWallLikeBuildingOrSite(world, wtx - 1, wty);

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
        StructureType doorType,
        int tileX,
        int tileY,
        StructureRotation rotation,
        float tileSize,
        bool isOpen,
        byte alpha)
    {
        SurfaceTarget target = new(null, batch, alpha);
        bool vertical = IsVerticalDoor(world, tileX, tileY, rotation);
        bool hasN = IsWallLikeBuildingOrSite(world, tileX, tileY - 1);
        bool hasS = IsWallLikeBuildingOrSite(world, tileX, tileY + 1);
        bool hasE = IsWallLikeBuildingOrSite(world, tileX + 1, tileY);
        bool hasW = IsWallLikeBuildingOrSite(world, tileX - 1, tileY);
        DrawDoorGeometry(in target, tileX * tileSize, tileY * tileSize, tileSize, doorType, vertical, isOpen, rotation, hasN, hasE, hasS, hasW);
    }

    /// <summary>Bakes a seamless 16-state autotiled wall into <paramref name="builder"/>.</summary>
    public static void BakeWall(
        ChunkMeshBuilder builder,
        int wtx,
        int wty,
        float x,
        float y,
        StructureType wallType,
        ChunkWorld2D world,
        float s)
    {
        bool hasN = IsWallConnectable(world, wtx, wty - 1);
        bool hasE = IsWallConnectable(world, wtx + 1, wty);
        bool hasS = IsWallConnectable(world, wtx, wty + 1);
        bool hasW = IsWallConnectable(world, wtx - 1, wty);

        SurfaceTarget t = new(builder, null, 255);
        float u = s / 32f;
        uint h = TileHash(wtx, wty);
        float topH = hasS ? 32f : 20f;

        (ColorRgba top, ColorRgba topAlt, ColorRgba front, ColorRgba frontDark, ColorRgba trim, ColorRgba hi) = WallPalette(wallType);
        top = VaryColor(top, h, 8);
        topAlt = VaryColor(topAlt, h ^ 0x9E37U, 8);

        // Exposed drop shadows only on open South & East faces (never between connected wall tiles)
        if (!hasS)
        {
            t.Rect(x, y + (32f * u), s, 4f * u, new ColorRgba(0, 0, 0, 62));
        }

        if (!hasE)
        {
            t.Rect(x + s, y + (2f * u), 3f * u, hasS ? s - (2f * u) : 30f * u, new ColorRgba(0, 0, 0, 36));
        }

        // Top crown fills [0..topH]; runs continuously into southern neighbor when hasS is true
        t.Rect(x, y, s, topH * u, top);

        if (wallType is StructureType.StoneWall or StructureType.SandstoneWall)
        {
            BakeMasonryWallCrown(in t, wtx, wty, x, y, u, topH, h, wallType == StructureType.SandstoneWall, topAlt, trim, frontDark, hi);
        }
        else if (wallType == StructureType.MetalWall)
        {
            BakeMetalWallCrown(in t, x, y, u, topH, hasN, hasE, hasS, hasW, topAlt, trim, hi);
        }
        else
        {
            BakeWoodWallCrown(in t, wtx, wty, x, y, u, topH, h, hasN, hasE, hasS, hasW, topAlt, trim, frontDark, hi);
        }

        // Sunlit top bevel only along exposed North crown edge
        if (!hasN)
        {
            t.Rect(x, y, s, 2f * u, hi);
        }

        // Outer border rims only on exposed West & East edges
        if (!hasW)
        {
            t.Rect(x, y, 2f * u, topH * u, trim);
        }

        if (!hasE)
        {
            t.Rect(x + ((32f - 2f) * u), y, 2f * u, topH * u, trim);
        }

        // 2.5D vertical South facade only when South face is open to air/floor
        if (!hasS)
        {
            t.Rect(x, y + (20f * u), s, 9.5f * u, front);
            t.Rect(x, y + (20f * u), s, 1.8f * u, trim); // recessed crown lip
            t.Rect(x, y + (29.5f * u), s, 2.5f * u, frontDark); // base plinth

            if (wallType is StructureType.StoneWall or StructureType.SandstoneWall)
            {
                t.Rect(x, y + (25f * u), s, 1f * u, trim);
                float offA = ((wtx & 1) == 0 ? 11f : 7f) * u;
                float offB = ((wtx & 1) == 0 ? 23f : 20f) * u;
                t.Rect(x + offA, y + (21.5f * u), 1.1f * u, 3.8f * u, trim);
                t.Rect(x + offB, y + (25.5f * u), 1.1f * u, 4f * u, trim);
            }
            else if (wallType == StructureType.MetalWall)
            {
                t.Rect(x + (15.4f * u), y + (21.5f * u), 1.2f * u, 8f * u, trim);
                t.Rect(x + (4f * u), y + (24.5f * u), 1.8f * u, 1.8f * u, hi);
                t.Rect(x + (26.2f * u), y + (24.5f * u), 1.8f * u, 1.8f * u, hi);
            }
            else
            {
                t.Rect(x + (9.5f * u), y + (21.5f * u), 1.1f * u, 8f * u, frontDark);
                t.Rect(x + (21.5f * u), y + (21.5f * u), 1.1f * u, 8f * u, frontDark);
            }

            if (!hasW)
            {
                t.Rect(x, y + (20f * u), 2f * u, 12f * u, frontDark);
            }

            if (!hasE)
            {
                t.Rect(x + (30f * u), y + (20f * u), 2f * u, 12f * u, frontDark);
            }
        }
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
        SurfaceTarget t = new(builder, null, 255);
        bool vertical = IsVerticalDoor(world, wtx, wty, rotation);
        bool isOpen = structure.DoorState != DoorState.Closed;
        bool hasN = IsWallLikeBuildingOrSite(world, wtx, wty - 1);
        bool hasS = IsWallLikeBuildingOrSite(world, wtx, wty + 1);
        bool hasE = IsWallLikeBuildingOrSite(world, wtx + 1, wty);
        bool hasW = IsWallLikeBuildingOrSite(world, wtx - 1, wty);

        DrawDoorGeometry(in t, x, y, s, structure.Type, vertical, isOpen, rotation, hasN, hasE, hasS, hasW);
    }

    /// <summary>
    /// Bakes smart seamless floor tiles covering the full <c>32x32</c> tile area with zero grass gaps,
    /// deterministic plank/flagstone variation, exposed-edge trim, and directional bridge railings.
    /// </summary>
    public static void BakeFloor(
        ChunkMeshBuilder builder,
        int wtx,
        int wty,
        float x,
        float y,
        StructureType floorType,
        ChunkWorld2D world,
        float s)
    {
        SurfaceTarget t = new(builder, null, 255);
        float u = s / 32f;
        uint h = TileHash(wtx, wty);

        if (floorType == StructureType.WoodBridge)
        {
            BakeWoodBridge(in t, wtx, wty, x, y, s, u, h, world);
            return;
        }

        bool hasN = HasFloorContinuity(world, wtx, wty - 1);
        bool hasE = HasFloorContinuity(world, wtx + 1, wty);
        bool hasS = HasFloorContinuity(world, wtx, wty + 1);
        bool hasW = HasFloorContinuity(world, wtx - 1, wty);

        // Exposed drop shadows only outside the floored room perimeter
        if (!hasS)
        {
            t.Rect(x, y + s, s, 2.5f * u, new ColorRgba(0, 0, 0, 48));
        }

        if (!hasE)
        {
            t.Rect(x + s, y + (1f * u), 2f * u, s, new ColorRgba(0, 0, 0, 34));
        }

        if (floorType == StructureType.StoneFloor)
        {
            BakeStoneFloorTiles(in t, wtx, wty, x, y, s, u, h, hasN, hasE, hasS, hasW);
        }
        else
        {
            BakeWoodPlankFloor(in t, wtx, wty, x, y, s, u, h, hasN, hasE, hasS, hasW, isDeck: floorType == StructureType.PlankDeck);
        }
    }

    private static void BakeWoodWallCrown(
        in SurfaceTarget t,
        int wtx,
        int wty,
        float x,
        float y,
        float u,
        float topH,
        uint h,
        bool hasN,
        bool hasE,
        bool hasS,
        bool hasW,
        ColorRgba grain,
        ColorRgba trim,
        ColorRgba dowel,
        ColorRgba hi)
    {
        bool verticalRun = (hasN || hasS) && !(hasE && hasW);
        if (verticalRun)
        {
            t.Rect(x + (10f * u), y, 1.2f * u, topH * u, grain);
            t.Rect(x + (21f * u), y, 1.2f * u, topH * u, grain);
            float jointY = (5f + ((h >> 4) % 10U)) * u;
            if (jointY + (2f * u) < topH * u)
            {
                t.Rect(x + (2f * u), y + jointY, 8f * u, 1f * u, grain);
            }
        }
        else
        {
            float rowA = 6.5f * u;
            float rowB = 13.5f * u;
            if (rowA < topH * u)
            {
                t.Rect(x, y + rowA, 32f * u, 1.2f * u, grain);
            }

            if (rowB < topH * u)
            {
                t.Rect(x, y + rowB, 32f * u, 1.2f * u, grain);
            }

            if (hasS && 23.5f * u < topH * u)
            {
                t.Rect(x, y + (23.5f * u), 32f * u, 1.2f * u, grain);
            }

            float jointX = (6f + ((uint)((wtx * 7) + (wty * 3)) % 18U)) * u;
            t.Rect(x + jointX, y + (1.5f * u), 1.1f * u, MathF.Min(5f, topH - 1.5f) * u, grain);
        }

        // Solid corner/junction beam post when walls turn or end
        bool isCornerOrEnd = (hasN ^ hasS) || (hasE ^ hasW) || (!hasN && !hasS && !hasE && !hasW);
        if (isCornerOrEnd)
        {
            t.Rect(x + (3f * u), y + (3f * u), 2.8f * u, 2.8f * u, dowel);
            t.Rect(x + (3.4f * u), y + (3.4f * u), 1.2f * u, 1f * u, hi);
            t.Rect(x + (26.2f * u), y + (3f * u), 2.8f * u, 2.8f * u, dowel);
            if (!hasE && !hasW)
            {
                t.Rect(x + (2f * u), y, 28f * u, 1f * u, trim);
            }
        }
    }

    private static void BakeMasonryWallCrown(
        in SurfaceTarget t,
        int wtx,
        int wty,
        float x,
        float y,
        float u,
        float topH,
        uint h,
        bool isSandstone,
        ColorRgba block,
        ColorRgba mortar,
        ColorRgba dark,
        ColorRgba hi)
    {
        float r0H = MathF.Min(8.5f, topH - 1f);
        bool flip = ((wtx + wty) & 1) != 0;
        ColorRgba b0 = VaryColor(block, h ^ 0x1111U, 10);
        ColorRgba b1 = VaryColor(block, h ^ 0x2222U, 10);

        if (r0H > 2f)
        {
            float split = flip ? 12f : 18f;
            t.Rect(x + (2f * u), y + (2f * u), (split - 3f) * u, (r0H - 2f) * u, b0);
            t.Rect(x + (split * u), y + (2f * u), (30f - split) * u, (r0H - 2f) * u, b1);
            t.Rect(x + ((split - 1f) * u), y, 1.1f * u, r0H * u, mortar);
        }

        if (topH > 11f)
        {
            t.Rect(x, y + (9.5f * u), 32f * u, 1.1f * u, mortar);
            float split2 = flip ? 21f : 11f;
            float r1H = MathF.Min(8.5f, topH - 11.5f);
            if (r1H > 1.5f)
            {
                t.Rect(x + (2f * u), y + (11f * u), (split2 - 3f) * u, r1H * u, b1);
                t.Rect(x + (split2 * u), y + (11f * u), (30f - split2) * u, r1H * u, b0);
                t.Rect(x + ((split2 - 1f) * u), y + (10f * u), 1.1f * u, (r1H + 1f) * u, mortar);
            }
        }

        if (topH > 22f)
        {
            t.Rect(x, y + (20.5f * u), 32f * u, 1.1f * u, mortar);
            t.Rect(x + (2f * u), y + (22f * u), 13f * u, 8f * u, b0);
            t.Rect(x + (17f * u), y + (22f * u), 13f * u, 8f * u, b1);
            t.Rect(x + (15.2f * u), y + (21f * u), 1.1f * u, 10f * u, mortar);
        }

        if (isSandstone && (h & 3U) == 0U && topH >= 18f)
        {
            t.Rect(x + (6f * u), y + (4.5f * u), 2.2f * u, 1.4f * u, dark);
            t.Rect(x + (24f * u), y + (14.5f * u), 1.8f * u, 1.3f * u, hi);
        }
    }

    private static void BakeMetalWallCrown(
        in SurfaceTarget t,
        float x,
        float y,
        float u,
        float topH,
        bool hasN,
        bool hasE,
        bool hasS,
        bool hasW,
        ColorRgba plateHi,
        ColorRgba seam,
        ColorRgba rivet)
    {
        t.Rect(x + (3f * u), y + (3f * u), 26f * u, MathF.Max(2f, topH - 6f) * u, plateHi);
        if (!hasN && !hasS)
        {
            t.Rect(x + (2f * u), y + (9.5f * u), 28f * u, 1.3f * u, seam);
        }

        if (!hasE && !hasW)
        {
            t.Rect(x + (15.3f * u), y + (2f * u), 1.4f * u, (topH - 4f) * u, seam);
        }

        // Corner rivets
        t.Rect(x + (4f * u), y + (4f * u), 2f * u, 2f * u, rivet);
        t.Rect(x + (26f * u), y + (4f * u), 2f * u, 2f * u, rivet);
        if (topH > 16f)
        {
            t.Rect(x + (4f * u), y + ((topH - 5f) * u), 2f * u, 2f * u, rivet);
            t.Rect(x + (26f * u), y + ((topH - 5f) * u), 2f * u, 2f * u, rivet);
        }
    }

    private static void DrawDoorGeometry(
        in SurfaceTarget t,
        float x,
        float y,
        float s,
        StructureType doorType,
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

    private static void BakeWoodPlankFloor(
        in SurfaceTarget t,
        int wtx,
        int wty,
        float x,
        float y,
        float s,
        float u,
        uint h,
        bool hasN,
        bool hasE,
        bool hasS,
        bool hasW,
        bool isDeck)
    {
        ColorRgba baseA = isDeck ? new ColorRgba(142, 108, 70, 255) : new ColorRgba(162, 126, 88, 255);
        ColorRgba baseB = isDeck ? new ColorRgba(126, 94, 60, 255) : new ColorRgba(148, 114, 78, 255);
        ColorRgba seam = isDeck ? new ColorRgba(34, 42, 36, 175) : new ColorRgba(58, 38, 22, 95);
        ColorRgba trim = isDeck ? new ColorRgba(92, 66, 40, 255) : new ColorRgba(112, 82, 52, 255);
        ColorRgba hi = new(255, 240, 215, 42);
        ColorRgba nail = new(65, 46, 28, 170);

        float plankH = s * 0.25f;
        for (int row = 0; row < 4; row++)
        {
            uint rowHash = TileHash((wtx * 5) + row, (wty * 7) + row);
            ColorRgba rowCol = VaryColor((row & 1) == 0 ? baseA : baseB, rowHash, 9);
            float py = y + (row * plankH);
            t.Rect(x, py, s, plankH, rowCol);
            t.Rect(x, py, s, 0.9f * u, hi);
            t.Rect(x, py + plankH - (1.0f * u), s, 1.0f * u, seam);

            // Deterministic staggered butt-joint per row so planks continue organically across tile borders
            if (((wtx + row) & 1) == 0 || isDeck)
            {
                float jointX = (4f + ((rowHash >> 5) % 24U)) * u;
                t.Rect(x + jointX, py, 1.0f * u, plankH, seam);
                t.Rect(x + MathF.Max(2f * u, jointX - (2.5f * u)), py + (plankH * 0.45f), 1.4f * u, 1.4f * u, nail);
            }
        }

        // Perimeter border trim only where floor meets open ground/water
        float edge = 2.2f * u;
        if (!hasN)
        {
            t.Rect(x, y, s, edge, trim);
            t.Rect(x, y, s, 1.1f * u, hi);
        }

        if (!hasS)
        {
            t.Rect(x, y + s - edge, s, edge, trim);
        }

        if (!hasW)
        {
            t.Rect(x, y, edge, s, trim);
        }

        if (!hasE)
        {
            t.Rect(x + s - edge, y, edge, s, trim);
        }

        if (isDeck && (!hasN || !hasS || !hasW || !hasE))
        {
            if (!hasN && !hasW)
            {
                t.Rect(x, y, 3.5f * u, 3.5f * u, seam);
            }

            if (!hasN && !hasE)
            {
                t.Rect(x + s - (3.5f * u), y, 3.5f * u, 3.5f * u, seam);
            }
        }

        _ = h;
    }

    private static void BakeStoneFloorTiles(
        in SurfaceTarget t,
        int wtx,
        int wty,
        float x,
        float y,
        float s,
        float u,
        uint h,
        bool hasN,
        bool hasE,
        bool hasS,
        bool hasW)
    {
        ColorRgba mortar = new(88, 92, 99, 255);
        ColorRgba stoneBase = new(142, 146, 154, 255);
        ColorRgba hi = new(255, 255, 255, 45);
        ColorRgba curb = new(108, 113, 122, 255);

        t.Rect(x, y, s, s, mortar);

        float rowH = 15f * u;
        float colW = 15f * u;
        bool stagger = (wty & 1) != 0;

        for (int r = 0; r < 2; r++)
        {
            float py = y + (0.5f * u) + (r * 16f * u);
            float offset = (r == 1 ^ stagger) ? 5f * u : 0f;
            for (int c = 0; c < 2; c++)
            {
                uint cellHash = TileHash((wtx * 2) + c, (wty * 2) + r);
                ColorRgba slab = VaryColor(stoneBase, cellHash ^ (h & 0xFFU), 12);
                float px = x + (0.5f * u) + (c * 16f * u) + (c == 0 ? offset * 0.25f : 0f);
                float w = c == 0 ? colW + (offset * 0.25f) : s - ((c * 16f * u) + (1f * u));
                t.Rect(px, py, MathF.Min(w, s - (px - x) - (0.5f * u)), rowH, slab);
                t.Rect(px + (1f * u), py + (1f * u), MathF.Max(2f, w - (3f * u)), 1.1f * u, hi);
            }
        }

        float edge = 2.2f * u;
        if (!hasN)
        {
            t.Rect(x, y, s, edge, curb);
            t.Rect(x, y, s, 1.1f * u, hi);
        }

        if (!hasS)
        {
            t.Rect(x, y + s - edge, s, edge, curb);
        }

        if (!hasW)
        {
            t.Rect(x, y, edge, s, curb);
        }

        if (!hasE)
        {
            t.Rect(x + s - edge, y, edge, s, curb);
        }
    }

    private static void BakeWoodBridge(
        in SurfaceTarget t,
        int wtx,
        int wty,
        float x,
        float y,
        float s,
        float u,
        uint h,
        ChunkWorld2D world)
    {
        bool hasN = HasBridgeOrFloor(world, wtx, wty - 1);
        bool hasS = HasBridgeOrFloor(world, wtx, wty + 1);
        bool hasE = HasBridgeOrFloor(world, wtx + 1, wty);
        bool hasW = HasBridgeOrFloor(world, wtx - 1, wty);
        bool verticalRun = (hasN || hasS) && !(hasE && hasW);

        ColorRgba waterShadow = new(0, 0, 0, 54);
        ColorRgba beam = new(96, 64, 34, 255);
        ColorRgba plankA = VaryColor(new ColorRgba(174, 128, 76, 255), h, 8);
        ColorRgba plankB = VaryColor(new ColorRgba(152, 108, 62, 255), h ^ 0x51U, 8);
        ColorRgba rail = new(118, 78, 42, 255);
        ColorRgba trim = new(62, 40, 20, 255);

        t.Rect(x + (1.5f * u), y + (3f * u), s, s, waterShadow);

        if (verticalRun)
        {
            t.Rect(x + (2f * u), y, 28f * u, s, beam);
            for (int i = 0; i < 4; i++)
            {
                float py = y + (i * 8f * u) + (0.6f * u);
                t.Rect(x + (3.5f * u), py, 25f * u, 6.8f * u, (i & 1) == 0 ? plankA : plankB);
                t.Rect(x + (3.5f * u), py + (6.4f * u), 25f * u, 0.7f * u, trim);
            }

            if (!hasW)
            {
                t.Rect(x + (1f * u), y, 3f * u, s, rail);
                t.Rect(x + (1f * u), y + (2f * u), 3.4f * u, 3.4f * u, trim);
                t.Rect(x + (1f * u), y + (26f * u), 3.4f * u, 3.4f * u, trim);
            }

            if (!hasE)
            {
                t.Rect(x + (28f * u), y, 3f * u, s, rail);
                t.Rect(x + (27.6f * u), y + (2f * u), 3.4f * u, 3.4f * u, trim);
                t.Rect(x + (27.6f * u), y + (26f * u), 3.4f * u, 3.4f * u, trim);
            }
        }
        else
        {
            t.Rect(x, y + (2f * u), s, 28f * u, beam);
            for (int i = 0; i < 4; i++)
            {
                float px = x + (i * 8f * u) + (0.6f * u);
                t.Rect(px, y + (3.5f * u), 6.8f * u, 25f * u, (i & 1) == 0 ? plankA : plankB);
                t.Rect(px + (6.4f * u), y + (3.5f * u), 0.7f * u, 25f * u, trim);
            }

            if (!hasN)
            {
                t.Rect(x, y + (1f * u), s, 3f * u, rail);
                t.Rect(x + (2f * u), y + (1f * u), 3.4f * u, 3.4f * u, trim);
                t.Rect(x + (26f * u), y + (1f * u), 3.4f * u, 3.4f * u, trim);
            }

            if (!hasS)
            {
                t.Rect(x, y + (28f * u), s, 3f * u, rail);
                t.Rect(x + (2f * u), y + (27.6f * u), 3.4f * u, 3.4f * u, trim);
                t.Rect(x + (26f * u), y + (27.6f * u), 3.4f * u, 3.4f * u, trim);
            }
        }
    }

    private static bool IsWallConnectable(ChunkWorld2D world, int tx, int ty) =>
        world.Buildings.TryGetStructure(tx, ty, out StructureTile s) &&
        !s.IsDestroyed &&
        WallAutotiler.CanConnectToWall(s.Category);

    private static bool IsWallLikeBuildingOrSite(ChunkWorld2D world, int tx, int ty)
    {
        if (IsWallConnectable(world, tx, ty))
        {
            return true;
        }

        return world.Construction.TryGetSiteAt(tx, ty, out _, out _, out ConstructionSite site) &&
               site.Type is StructureType.WoodWall or StructureType.StoneWall or StructureType.SandstoneWall or
               StructureType.MetalWall or StructureType.WoodDoor or StructureType.StoneDoor or
               StructureType.MetalDoor or StructureType.RoofPillar;
    }

    private static bool HasFloorContinuity(ChunkWorld2D world, int tx, int ty)
    {
        if (world.Buildings.TryGetStructure(tx, ty, out StructureTile s) && !s.IsDestroyed)
        {
            if (s.Category == StructureCategory.Floor || WallAutotiler.CanConnectToWall(s.Category))
            {
                return true;
            }
        }

        return world.Construction.TryGetRecord(tx, ty, out StructureRecord rec) && rec.FloorBeneath != StructureType.None;
    }

    private static bool HasBridgeOrFloor(ChunkWorld2D world, int tx, int ty) =>
        world.Buildings.TryGetStructure(tx, ty, out StructureTile s) &&
        !s.IsDestroyed &&
        s.Category == StructureCategory.Floor;

    private static (ColorRgba Top, ColorRgba TopAlt, ColorRgba Front, ColorRgba FrontDark, ColorRgba Trim, ColorRgba Hi) WallPalette(StructureType type)
    {
        if (type == StructureType.StoneWall)
        {
            return (
                new ColorRgba(138, 144, 153, 255),
                new ColorRgba(158, 165, 177, 255),
                new ColorRgba(92, 97, 107, 255),
                new ColorRgba(63, 68, 78, 255),
                new ColorRgba(52, 56, 65, 255),
                new ColorRgba(255, 255, 255, 92));
        }

        if (type == StructureType.SandstoneWall)
        {
            return (
                new ColorRgba(216, 180, 126, 255),
                new ColorRgba(232, 201, 149, 255),
                new ColorRgba(184, 136, 80, 255),
                new ColorRgba(140, 100, 54, 255),
                new ColorRgba(134, 98, 56, 255),
                new ColorRgba(255, 246, 224, 96));
        }

        if (type == StructureType.MetalWall)
        {
            return (
                new ColorRgba(106, 114, 128, 255),
                new ColorRgba(126, 136, 150, 255),
                new ColorRgba(55, 65, 81, 255),
                new ColorRgba(31, 41, 55, 255),
                new ColorRgba(38, 46, 58, 255),
                new ColorRgba(218, 226, 238, 185));
        }

        return (
            new ColorRgba(155, 115, 73, 255),
            new ColorRgba(126, 91, 54, 255),
            new ColorRgba(95, 70, 45, 255),
            new ColorRgba(68, 48, 29, 255),
            new ColorRgba(76, 54, 32, 255),
            new ColorRgba(255, 238, 210, 88));
    }

    private static (ColorRgba Jamb, ColorRgba JambHi, ColorRgba Panel, ColorRgba PanelDark, ColorRgba Strap, ColorRgba Handle, ColorRgba Sill) DoorPalette(StructureType type)
    {
        if (type == StructureType.StoneDoor)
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

        if (type == StructureType.MetalDoor)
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

    private static uint TileHash(int x, int y)
    {
        unchecked
        {
            uint h = ((uint)x * 0x9E3779B1U) ^ ((uint)y * 0x85EBCA77U);
            h ^= h >> 16;
            h *= 0x7FEB352DU;
            h ^= h >> 15;
            return h;
        }
    }

    private static ColorRgba VaryColor(ColorRgba c, uint hash, int deltaRange)
    {
        int span = (deltaRange * 2) + 1;
        int delta = (int)(hash % (uint)span) - deltaRange;
        return new ColorRgba(
            (byte)Math.Clamp(c.R + delta, 0, 255),
            (byte)Math.Clamp(c.G + delta, 0, 255),
            (byte)Math.Clamp(c.B + (delta / 2), 0, 255),
            c.A);
    }
}
