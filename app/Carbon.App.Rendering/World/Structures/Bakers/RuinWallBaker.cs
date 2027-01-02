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
    private const float WallWest = 8f;
    private const float WallEast = 24f;
    private const float WallNorth = 18f;
    private const float WallSouth = 28f;
    private const float BandFrom = 9f;
    private const float BandHigh = 4.5f;
    private const float BlockRun = 14f;
    // How far a free end steps down at its first and second block.
    private const float Step = 7f;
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
        bool south = (sides & Neighbours.South) != 0;
        bool east = (sides & Neighbours.East) != 0;
        bool west = (sides & Neighbours.West) != 0;
        Brush t = new(builder, x, y, tileSize / 32f, wtx * 32f, wty * 32f, stones);
        float left = Crest(wtx * 2, wty * 2);
        float right = Crest((wtx * 2) + 1, wty * 2);
        float middle = MathF.Max(left, right);

        // A face shows where nothing south of it stands as high: the step down to a lower neighbour is a face too.
        bool stepsSouth = south && middle > Middle(wtx, wty + 1);
        switch (sides)
        {
            case Neighbours.None:
                Segment(in t, WallWest, WallNorth, WallEast, WallSouth, middle - (2f * Step), true, false, true, true);
                Fallen(in t, 25f, 25f);
                break;
            case Neighbours.West:
                Segment(in t, 0f, WallNorth, 12f, WallSouth, left, true, false, false, false);
                Segment(in t, 12f, WallNorth, 20f, WallSouth, left - Step, true, false, false, false);
                Segment(in t, 20f, WallNorth + 1.5f, 27f, WallSouth, left - (2f * Step), true, false, false, true);
                Fallen(in t, 30f, 24f);
                break;
            case Neighbours.East:
                Segment(in t, 5f, WallNorth + 1.5f, 12f, WallSouth, right - (2f * Step), true, false, true, false);
                Segment(in t, 12f, WallNorth, 20f, WallSouth, right - Step, true, false, false, false);
                Segment(in t, 20f, WallNorth, 32f, WallSouth, right, true, false, false, false);
                Fallen(in t, -4f, 25f);
                break;
            case Neighbours.North:
                Segment(in t, WallWest, 0f, WallEast, 16f, middle, true, true, true, true);
                Segment(in t, WallWest, 16f, WallEast, 23f, middle - Step, true, true, true, true);
                Segment(in t, WallWest + 1.5f, 23f, WallEast - 1.5f, 29f, middle - (2f * Step), true, false, true, true);
                Fallen(in t, 24f, 27f);
                break;
            case Neighbours.South:
                Segment(in t, WallWest + 1.5f, 4f, WallEast - 1.5f, 14f, middle - (2f * Step), true, false, true, true);
                Segment(in t, WallWest, 14f, WallEast, 24f, middle - Step, true, false, true, true);
                Segment(in t, WallWest, 24f, WallEast, 32f, middle, stepsSouth, false, true, true);
                Fallen(in t, 1f, 12f);
                break;
            default:
                Joined(in t, north, east, south, west, left, right, stepsSouth);
                break;
        }

        Detail(in t, wtx, wty, north && south && !east && !west, !south, middle);
    }

    // A wall that goes on two ways or more: its arms and its middle, north to south so that what is nearer covers what is
    // behind it.
    private static void Joined(
        in Brush t, bool north, bool east, bool south, bool west, float left, float right, bool stepsSouth)
    {
        float middle = MathF.Max(left, right);
        if (!east && !west)
        {
            // A run from north to south is one piece from edge to edge, so its stones are not cut inside a tile.
            Segment(in t, WallWest, north ? 0f : WallNorth, WallEast, south ? 32f : WallSouth, middle, !south || stepsSouth, north, true, true);
            return;
        }

        if (north)
        {
            Segment(in t, WallWest, 0f, WallEast, WallNorth, middle, false, true, true, true);
        }

        float from = west ? 0f : WallWest;
        float to = east ? 32f : WallEast;
        if (from < 16f)
        {
            bool face = !south || from < WallWest || stepsSouth;
            Segment(in t, from, WallNorth, 16f, WallSouth, left, face, north && from >= WallWest, !west, false);
        }

        if (to > 16f)
        {
            bool face = !south || to > WallEast || stepsSouth;
            Segment(in t, 16f, WallNorth, to, WallSouth, right, face, north && to <= WallEast, false, !east);
        }

        if (south)
        {
            Segment(in t, WallWest, WallSouth, WallEast, 32f, middle, stepsSouth, true, true, true);
        }
    }

    // The height the middle of a wall's tile stands at.
    private static float Middle(int wtx, int wty) => MathF.Max(Crest(wtx * 2, wty * 2), Crest((wtx * 2) + 1, wty * 2));

    // One piece of the plan: its face down to the ground where one shows, and its top.
    private static void Segment(
        in Brush t, float x0, float y0, float x1, float y1, float height, bool face, bool joinedNorth, bool openWest, bool openEast)
    {
        RuinStones stones = t.Stones;
        float top = y0 - height;
        float bottom = y1 - height;
        if (face)
        {
            if (y1 < 32f)
            {
                t.Rect(x0, y1, x1, y1 + 4.5f, s_shadeNear);
                t.Rect(x0 + 3f, y1 + 4.5f, x1 + 3f, y1 + 9f, s_shadeFar);
                t.Rect(x0, y1 - Line, x1, y1, stones.Outline);
            }

            Courses(in t, x0, y1 < 32f ? y1 - Line : y1, x1, height);
        }

        // A run from north to south is narrow and long; everything else is cut along the way east.
        Crown(in t, x0, top, x1, bottom, x0 >= WallWest && x1 <= WallEast && y1 - y0 >= 8f && joinedNorth, height);

        // Light from the upper left: a bright edge there, the turned side to the east.
        if (openWest)
        {
            t.Rect(x0, top, x0 + Line, bottom, stones.Lit);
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
            // The front edge of the crown: its bright lip and the shade it throws on the face.
            t.Rect(x0, bottom - Line, x1, bottom, stones.Lit);
            t.Rect(x0, bottom, x1, bottom + Line, stones.Seam);
        }
    }

    // The top seen from above: the same stones as on the front, their joints uneven, some laid two side by side.
    private static void Crown(in Brush t, float x0, float top, float x1, float bottom, bool northward, float height)
    {
        RuinStones stones = t.Stones;
        t.Rect(x0, top, x1, bottom, stones.Crest);
        int course = northward ? 7 : 1;

        // A stone keeps its place on the crown of a north to south run whatever height the tile stands at.
        float origin = northward ? t.WorldY - height : t.WorldX;
        float start = northward ? top : x0;
        float end = northward ? bottom : x1;
        int first = (int)MathF.Floor((origin + start) / BlockRun) - 1;
        float from = Boundary(first, course) - origin;
        for (int i = first; from < end; i++)
        {
            float to = Boundary(i + 1, course) - origin;
            float low = MathF.Max(from, start);
            float high = MathF.Min(to, end);
            uint hash = CellHash.Of(i, course + ((northward ? (int)(t.WorldX / 32f) : (int)(t.WorldY / 32f)) * 11), JointSalt + 2u);
            bool pair = hash % (northward ? 5u : 3u) == 0u;
            if (high > low)
            {
                // Each stone is a block of its own: lit where it faces the light, turned away below and to the right.
                ColorRgba tone = ((hash >> 3) % 4u) switch
                {
                    0u => stones.Lit,
                    1u => stones.Face,
                    _ => stones.Crest,
                };
                if (northward)
                {
                    // Only a stone's own ends are shaded: where a piece of the plan cuts it, it runs on.
                    Stone(in t, x0, low, x1, high, tone, from >= start, to <= end);
                    if (pair)
                    {
                        float cut = x0 + ((x1 - x0) * 0.5f) + ((hash >> 6) % 3u * Line) - Line;
                        t.Rect(cut, low, cut + Line, high, stones.Seam);
                    }
                }
                else
                {
                    Stone(in t, low, top, high, bottom, tone, true, true);
                    if (pair)
                    {
                        float cut = top + ((bottom - top) * 0.5f) + ((hash >> 6) % 2u * Line) - Line;
                        t.Rect(low, cut, high, cut + Line, stones.Seam);
                    }
                }
            }

            // The joint at the far end of the stone.
            if (to > start && to < end)
            {
                if (northward)
                {
                    t.Rect(x0, to - Line, x1, to + Line, stones.Seam);
                }
                else
                {
                    t.Rect(to - Line, top, to + Line, bottom, stones.Seam);
                }
            }

            from = to;
        }
    }

    private static void Stone(
        in Brush t, float x0, float y0, float x1, float y1, ColorRgba tone, bool farEnd, bool nearEnd)
    {
        RuinStones stones = t.Stones;
        t.Rect(x0, y0, x1, y1, tone);
        if (farEnd)
        {
            t.Rect(x0, y0 + Line, x1, MathF.Min(y1, y0 + (2f * Line)), stones.Lit);
        }

        if (nearEnd)
        {
            t.Rect(x0, MathF.Max(y0, y1 - (2f * Line)), x1, y1 - Line, stones.Shade);
        }
    }

    // A stone or two that came down from a free end.
    private static void Fallen(in Brush t, float x, float y)
    {
        RuinStones stones = t.Stones;
        t.Rect(x + 3f, y + 7.5f, x + 12f, y + 10.5f, s_shadeNear);
        t.Rect(x - Line, y - Line, x + 10.5f, y + 9f, stones.Outline);
        t.Rect(x, y, x + 9f, y + 7.5f, stones.Shade);
        t.Rect(x, y, x + 9f, y + 4.5f, stones.Face);
        t.Rect(x, y, x + 7.5f, y + Line, stones.Crest);
        t.Rect(x + 9f, y + 7.5f, x + 13.5f, y + 12f, stones.Outline);
        t.Rect(x + 10.5f, y + 9f, x + 13.5f, y + 10.5f, stones.Face);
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
        float x = sideways ? WallWest + Line : 4.5f + ((hash >> 8) % 12u * Line);
        float top = (sideways ? 12f : WallNorth) - height;
        if (what == 0u)
        {
            // A stone is gone from the crest: its bed, in shade, and the lit lip under it.
            t.Rect(x, top, x + 9f, top + 6f, stones.Seam);
            t.Rect(x + 1.5f, top + 4.5f, x + 9f, top + 6f, stones.Lit);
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
        return 19f + (MathF.Round(float.Lerp(top, bottom, ty) * 2.4f) * 3f);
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
