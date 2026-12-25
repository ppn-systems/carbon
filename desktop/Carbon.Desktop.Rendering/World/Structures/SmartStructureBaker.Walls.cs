// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Structures;

internal static partial class SmartStructureBaker
{
    private static readonly ColorRgba s_wallShadeNear = SunShadow.Shade(70);
    private static readonly ColorRgba s_wallShadeFar = SunShadow.Shade(35);

    /// <summary>Bakes a seamless 16-state autotiled wall into <paramref name="builder"/>.</summary>
    public static void BakeWall(
        ChunkMeshBuilder builder,
        int wtx,
        int wty,
        float x,
        float y,
        StructureKind wallType,
        ChunkWorld2D world,
        float s)
    {
        bool hasN = StructureNeighbours.IsWallConnectable(world, wtx, wty - 1);
        bool hasE = StructureNeighbours.IsWallConnectable(world, wtx + 1, wty);
        bool hasS = StructureNeighbours.IsWallConnectable(world, wtx, wty + 1);
        bool hasW = StructureNeighbours.IsWallConnectable(world, wtx - 1, wty);

        StructureSurface t = new(builder, null, 255);
        float u = s / 32f;
        uint h = TileVariation.TileHash(wtx, wty);
        float topH = hasS ? 32f : 20f;

        (ColorRgba top, ColorRgba topAlt, ColorRgba front, ColorRgba frontDark, ColorRgba trim, ColorRgba hi) = WallPalette(wallType);
        top = TileVariation.VaryColor(top, h, 8);
        topAlt = TileVariation.VaryColor(topAlt, h ^ 0x9E37U, 8);

        // Exposed drop shadows only on open South & East faces (never between connected wall tiles)
        if (!hasS)
        {
            t.Rect(x, y + (32f * u), s, 3f * u, s_wallShadeNear);
            t.Rect(x, y + (35f * u), s, 4f * u, s_wallShadeFar);
        }

        if (!hasE)
        {
            float height = hasS ? s - (3f * u) : 29f * u;
            t.Rect(x + s, y + (3f * u), 3f * u, height, s_wallShadeNear);
            t.Rect(x + s + (3f * u), y + (3f * u), 4f * u, height, s_wallShadeFar);
        }

        // Top crown fills [0..topH]; runs continuously into southern neighbor when hasS is true
        t.Rect(x, y, s, topH * u, top);

        if (wallType is StructureKind.StoneWall or StructureKind.SandstoneWall)
        {
            BakeMasonryWallCrown(in t, wtx, wty, x, y, u, topH, h, wallType == StructureKind.SandstoneWall, topAlt, trim, frontDark, hi);
        }
        else if (wallType == StructureKind.MetalWall)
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

            if (wallType is StructureKind.StoneWall or StructureKind.SandstoneWall)
            {
                t.Rect(x, y + (25f * u), s, 1f * u, trim);
                float offA = ((wtx & 1) == 0 ? 11f : 7f) * u;
                float offB = ((wtx & 1) == 0 ? 23f : 20f) * u;
                t.Rect(x + offA, y + (21.5f * u), 1.1f * u, 3.8f * u, trim);
                t.Rect(x + offB, y + (25.5f * u), 1.1f * u, 4f * u, trim);
            }
            else if (wallType == StructureKind.MetalWall)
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

    private static void BakeWoodWallCrown(
        in StructureSurface t,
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
        in StructureSurface t,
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
        ColorRgba b0 = TileVariation.VaryColor(block, h ^ 0x1111U, 10);
        ColorRgba b1 = TileVariation.VaryColor(block, h ^ 0x2222U, 10);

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
        in StructureSurface t,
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

    private static (ColorRgba Top, ColorRgba TopAlt, ColorRgba Front, ColorRgba FrontDark, ColorRgba Trim, ColorRgba Hi) WallPalette(StructureKind type)
    {
        if (type == StructureKind.StoneWall)
        {
            return (
                new ColorRgba(138, 144, 153, 255),
                new ColorRgba(158, 165, 177, 255),
                new ColorRgba(92, 97, 107, 255),
                new ColorRgba(63, 68, 78, 255),
                new ColorRgba(52, 56, 65, 255),
                new ColorRgba(255, 255, 255, 92));
        }

        if (type == StructureKind.SandstoneWall)
        {
            return (
                new ColorRgba(216, 180, 126, 255),
                new ColorRgba(232, 201, 149, 255),
                new ColorRgba(184, 136, 80, 255),
                new ColorRgba(140, 100, 54, 255),
                new ColorRgba(134, 98, 56, 255),
                new ColorRgba(255, 246, 224, 96));
        }

        if (type == StructureKind.MetalWall)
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
}
