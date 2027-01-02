// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Rendering.Cells;
using Carbon.App.Rendering.Common.Mines;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;
using Carbon.Maps.Underworld;

namespace Carbon.App.Rendering.World.Structures.Bakers;

/// <summary>
/// Bakes a wall of a ruin of the underworld, joined to its four neighbours: large blocks in uneven courses, one dark band
/// at one height through every wall, a crest that rises and falls along it and steps down at a free end.
/// </summary>
internal static class RuinWallBaker
{
    // In units of a tile of 32: the plan of a wall lies from WallWest to WallEast across and from WallNorth to WallSouth.
    private const float WallWest = 7f;
    private const float WallEast = 25f;
    private const float WallNorth = 13f;
    private const float WallSouth = 28f;
    private const float BandFrom = 9f;
    private const float BandHigh = 3f;
    private const float BlockRun = 15f;
    private const float Line = 1.5f;
    private const uint CrestSalt = 431u;
    private const uint JointSalt = 433u;
    private const uint DetailSalt = 439u;

    private static readonly ColorRgba s_shadeNear = new(0x12, 0x16, 0x28, 130);
    private static readonly ColorRgba s_shadeFar = new(0x12, 0x16, 0x28, 60);

    /// <summary>Gets the sides on which a wall runs on into a neighbour.</summary>
    public static Neighbours Mask(ChunkWorld2D world, int tx, int ty) => StructureNeighbours.Around(world, tx, ty, Joins);

    private static bool Joins(ChunkWorld2D world, int tx, int ty) =>
        world.Buildings.TryGetStructure(tx, ty, out StructureTile piece) && !piece.IsDestroyed && RuinWalls.Joins(piece.Type);

    /// <summary>Bakes the wall of one tile.</summary>
    public static void Bake(ChunkMeshBuilder builder, int wtx, int wty, float x, float y, ChunkWorld2D world, RuinStones stones, float tileSize)
    {
        Neighbours sides = Mask(world, wtx, wty);
        bool north = (sides & Neighbours.North) != 0;
        bool east = (sides & Neighbours.East) != 0;
        bool south = (sides & Neighbours.South) != 0;
        bool west = (sides & Neighbours.West) != 0;
        Brush t = new(builder, x, y, tileSize / 32f, wtx * 32f, wty * 32f, stones);
        int ways = (north ? 1 : 0) + (east ? 1 : 0) + (south ? 1 : 0) + (west ? 1 : 0);

        float left = Crest(wtx * 2, wty * 2);
        float right = Crest((wtx * 2) + 1, wty * 2);
        if (ways <= 1)
        {
            // A free end steps down to it; a lone stump is low all over.
            bool lone = ways == 0;
            left -= lone || east ? 9f : west ? 2f : 5f;
            right -= lone || west ? 9f : east ? 2f : 5f;
        }

        float middle = MathF.Max(left, right);

        // North to south, so that what is nearer covers what is behind it.
        if (north)
        {
            Part(in t, WallWest, 0f, WallEast, WallNorth, middle, false, true, true, true);
        }

        float from = west ? 0f : WallWest;
        float to = east ? 32f : WallEast;
        if (from < 16f)
        {
            Part(in t, from, WallNorth, 16f, WallSouth, left, !(south && from >= WallWest), north, !west, false);
        }

        if (to > 16f)
        {
            Part(in t, 16f, WallNorth, to, WallSouth, right, !(south && to <= WallEast), north, false, !east);
        }

        if (south)
        {
            Part(in t, WallWest, WallSouth, WallEast, 32f, middle, false, true, true, true);
        }

        Detail(in t, wtx, wty, north && south && !east && !west, !south, middle);
    }

    // One piece of the plan: its face down to the ground where nothing stands south of it, and its top.
    private static void Part(
        in Brush t, float x0, float y0, float x1, float y1, float height, bool face, bool joinedNorth, bool openWest, bool openEast)
    {
        RuinStones stones = t.Stones;
        float top = y0 - height;
        float bottom = y1 - height;
        if (face)
        {
            t.Rect(x0, y1, x1, y1 + 4.5f, s_shadeNear);
            t.Rect(x0 + 3f, y1 + 4.5f, x1 + 3f, y1 + 9f, s_shadeFar);
            Courses(in t, x0, y1, x1, height);
            t.Rect(x0, y1 - Line, x1, y1, stones.Outline);
        }

        // The top, cut into stones along the way the wall runs.
        t.Rect(x0, top, x1, bottom, stones.Crest);
        bool across = x1 - x0 > y1 - y0 || !joinedNorth;
        if (x0 >= WallWest && x1 <= WallEast && (y1 <= WallNorth || y0 >= WallSouth))
        {
            across = false;
        }

        float origin = across ? t.WorldX : t.WorldY - height;
        float start = across ? x0 : top;
        float end = across ? x1 : bottom;
        for (int i = (int)MathF.Floor((origin + start) / BlockRun) - 1; ; i++)
        {
            float at = Boundary(i, across ? 91 : 97) - origin;
            if (at >= end)
            {
                break;
            }

            if (at <= start)
            {
                continue;
            }

            if (across)
            {
                t.Rect(at, top, at + Line, bottom, stones.Shade);
            }
            else
            {
                t.Rect(x0, at, x1, at + Line, stones.Shade);
            }
        }

        // Light from the upper left: a bright edge there, the turned side to the east.
        if (openWest)
        {
            t.Rect(x0, top, x0 + 3f, bottom, stones.Lit);
            t.Rect(x0 - 3f, top, x0, face ? y1 : bottom, stones.Outline);
        }

        if (openEast)
        {
            t.Rect(x1 - 3f, top, x1, bottom, stones.Face);
            t.Rect(x1, top, x1 + 3f, face ? y1 : bottom, stones.Outline);
            t.Rect(x1 + 3f, y1 - height, x1 + 7f, y1 + 3f, s_shadeNear);
        }

        if (!joinedNorth)
        {
            t.Rect(x0, top, x1, top + Line, stones.Lit);
            t.Rect(x0, top - Line, x1, top, stones.Outline);
        }

        if (face)
        {
            // The front edge of the crest: its bright lip and the shade it throws on the face.
            t.Rect(x0, bottom - Line, x1, bottom, stones.Lit);
            t.Rect(x0, bottom, x1, bottom + 3f, stones.Seam);
        }
    }

    // The face: blocks in uneven courses below and above the band, each with its lit upper edge.
    private static void Courses(in Brush t, float x0, float ground, float x1, float height)
    {
        RuinStones stones = t.Stones;
        t.Rect(x0, ground - height, x1, ground, stones.Seam);
        Course(in t, x0, x1, ground - BandFrom, ground - Line, 0);
        t.Rect(x0, ground - BandFrom - BandHigh, x1, ground - BandFrom, stones.Band);
        Course(in t, x0, x1, ground - height, ground - BandFrom - BandHigh - Line, 1);
    }

    private static void Course(in Brush t, float x0, float x1, float top, float bottom, int course)
    {
        RuinStones stones = t.Stones;
        if (bottom - top < 2f)
        {
            return;
        }

        int first = (int)MathF.Floor((t.WorldX + x0) / BlockRun) - 1;
        float from = Boundary(first, course) - t.WorldX;
        for (int i = first; from < x1; i++)
        {
            float to = Boundary(i + 1, course) - t.WorldX;
            float left = MathF.Max(from, x0);
            float right = MathF.Min(to - Line, x1);
            if (right > left)
            {
                uint hash = CellHash.Of(i, course, JointSalt);
                ColorRgba stone = (hash & 3u) == 0u ? stones.Shade : stones.Face;
                float sunk = (hash >> 4) % 4u == 0u ? 1.5f : 0f;
                t.Rect(left, top + sunk, right, bottom, stone);
                t.Rect(left, top + sunk, right, top + sunk + Line, stones.Lit);
            }

            from = to;
        }
    }

    // Where the i-th joint of a course lies across the world, in units.
    private static float Boundary(int i, int course) => (i * BlockRun) + (CellHash.Of(i, course, JointSalt + 1u) % 5u * Line) - 3f;

    // At most one detail a tile, most tiles none: a notch broken out of the crest, or the land's one growth.
    private static void Detail(in Brush t, int wtx, int wty, bool sideways, bool hasFace, float height)
    {
        RuinStones stones = t.Stones;
        uint hash = CellHash.Of(wtx, wty, DetailSalt);
        uint what = hash % 10u;
        float x = sideways ? 9f + ((hash >> 8) % 6u * Line) : 4.5f + ((hash >> 8) % 12u * Line);
        float top = (sideways ? 12f : WallNorth) - height;
        if (what == 0u)
        {
            // A stone is gone from the crest: its bed, in shade, and the lit lip under it.
            t.Rect(x, top, x + 9f, top + 7.5f, stones.Seam);
            t.Rect(x + 1.5f, top + 6f, x + 9f, top + 7.5f, stones.Lit);
            return;
        }

        if (what > 3u)
        {
            return;
        }

        float low = WallSouth - BandFrom - BandHigh;
        switch (stones.Grows)
        {
            case RuinGrowth.Moss:
                t.Rect(x, top + 1.5f, x + 9f, top + 6f, stones.Growth);
                t.Rect(x + 3f, top + 6f, x + 13.5f, top + 9f, stones.Growth);
                t.Rect(x + 1.5f, top + 1.5f, x + 6f, top + 3f, stones.GrowthLit);
                t.Rect(x + 7.5f, top + 6f, x + 10.5f, top + 7.5f, stones.GrowthLit);
                break;
            case RuinGrowth.Silt when hasFace:
                t.Rect(x - 1.5f, WallSouth - 3f, x + 15f, WallSouth, stones.Growth);
                t.Rect(x + 1.5f, WallSouth - 6f, x + 10.5f, WallSouth - 3f, stones.Growth);
                t.Rect(x + 1.5f, WallSouth - 6f, x + 7.5f, WallSouth - 4.5f, stones.GrowthLit);
                break;
            case RuinGrowth.Crystal:
                t.Rect(x, top - 3f, x + 3f, top + 4.5f, stones.Growth);
                t.Rect(x + 4.5f, top - 6f, x + 7.5f, top + 6f, stones.Growth);
                t.Rect(x + 9f, top - 1.5f, x + 12f, top + 4.5f, stones.Growth);
                t.Rect(x + 4.5f, top - 6f, x + 6f, top + 1.5f, stones.GrowthLit);
                break;
            case RuinGrowth.Soot when hasFace:
                t.Rect(x - 1.5f, low - 4.5f, x + 10.5f, WallSouth - 1.5f, new ColorRgba(0x14, 0x0C, 0x10, 110));
                if (what == 1u)
                {
                    t.Rect(x + 3f, low, x + 4.5f, low + 4.5f, stones.GrowthLit);
                    t.Rect(x + 4.5f, low + 4.5f, x + 7.5f, low + 6f, stones.GrowthLit);
                }

                break;
            case RuinGrowth.Silt:
            case RuinGrowth.Soot:
            default:
                // Nothing of these lies where no face shows.
                break;
        }
    }

    private static float Crest(int hx, int hy)
    {
        float fx = hx / 3f;
        float fy = hy / 3f;
        int x0 = (int)MathF.Floor(fx);
        int y0 = (int)MathF.Floor(fy);
        float tx = fx - x0;
        float ty = fy - y0;
        float top = float.Lerp(CellHash.Unit(x0, y0, CrestSalt), CellHash.Unit(x0 + 1, y0, CrestSalt), tx);
        float bottom = float.Lerp(CellHash.Unit(x0, y0 + 1, CrestSalt), CellHash.Unit(x0 + 1, y0 + 1, CrestSalt), tx);
        return 13f + (MathF.Round(float.Lerp(top, bottom, ty) * 4.6f) * 3f);
    }

    // Rectangles in the units of one tile, from its top left corner; they may stand above and beside it.
    private readonly record struct Brush(
        ChunkMeshBuilder Builder, float X, float Y, float Scale, float WorldX, float WorldY, RuinStones Stones)
    {
        public void Rect(float x0, float y0, float x1, float y1, ColorRgba color)
        {
            if (x1 > x0 && y1 > y0)
            {
                this.Builder.AddRectangle(
                    new RectangleF(this.X + (x0 * this.Scale), this.Y + (y0 * this.Scale), (x1 - x0) * this.Scale, (y1 - y0) * this.Scale),
                    color);
            }
        }
    }
}
