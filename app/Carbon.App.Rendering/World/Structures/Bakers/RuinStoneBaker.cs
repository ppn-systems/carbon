// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.Common.Mines;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;

namespace Carbon.App.Rendering.World.Structures.Bakers;

/// <summary>
/// Bakes the carved stone of a ruin of the underworld, whole, leaning or split by its tile, with the Root Flame cut into
/// it and the region's growth at its foot.
/// </summary>
internal static class RuinStoneBaker
{
    // The stone in units of a tile of 32, from its top down, a course of the silhouette at a time.
    private const float Foot = 29f;
    private const float Top = -15f;
    private const float Course = 3f;
    private const float FlameUnit = 1f;
    private const float FlameMiddle = 7f;

    private static readonly ColorRgba s_shade = new(0x12, 0x16, 0x28, 120);

    /// <summary>The three looks of a stone.</summary>
    internal enum Look : byte
    {
        Whole = 0,
        Leaning = 1,
        Split = 2,
    }

    /// <summary>Gets the look of the stone on a tile.</summary>
    public static Look LookAt(int wtx, int wty) => (Look)(TileVariation.TileHash(wtx, wty) % 3u);

    /// <summary>Bakes the stone of one tile.</summary>
    public static void Bake(ChunkMeshBuilder builder, int wtx, int wty, float x, float y, RuinStones stones, float tileSize)
    {
        Look look = LookAt(wtx, wty);
        float u = tileSize / 32f;
        Brush t = new(builder, x, y, u);
        t.Rect(3f, Foot - 3f, 32f, Foot + 3f, s_shade);
        t.Rect(6f, Foot + 3f, 29f, Foot + 4.5f, s_shade);
        int courses = (int)((Foot - Top) / Course) + 1;
        for (int i = 0; i < courses; i++)
        {
            float top = Top + (i * Course);
            float bottom = MathF.Min(top + Course, Foot);

            // A rounded head: the first courses are drawn in.
            float inset = i == 0 ? 6f : i == 1 ? 3f : i == 2 ? 1.5f : 0f;
            float left = 7f + inset;
            float right = 25f - inset;
            if (look == Look.Split)
            {
                // Two halves with a gap that wanders; the right one has slid down and aside.
                float cleft = 16f + (i % 3 * 1.5f) - 1.5f;
                Band(in t, left - 1.5f, cleft - 1.5f, top, bottom, i, stones);
                float drop = i < 2 ? 0f : 3f;
                Band(in t, cleft + 3f, right + 3f, top + (i < 2 ? 4.5f : drop), bottom + (i < 2 ? 4.5f : drop), i, stones);
                continue;
            }

            float lean = look == Look.Leaning ? MathF.Round((Foot - top) / 9f) * 1.5f : 0f;
            Band(in t, left + lean, right + lean, top, bottom, i, stones);
        }

        foreach ((int cx, int cy, int wide, int high) in RootFlame.Groove)
        {
            float top = FlameMiddle + (cy * FlameUnit);
            float left = 16f + (cx * FlameUnit);
            if (look == Look.Leaning)
            {
                left += MathF.Round((Foot - top) / 9f) * 1.5f;
            }
            else if (look == Look.Split)
            {
                left += cx < 0 ? -1.5f : 3f;
                top += cx < 0 ? 0f : 3f;
            }

            t.Rect(left, top, left + (wide * FlameUnit), top + (high * FlameUnit), stones.Seam);
        }

        Growth(in t, stones, look);
        if (look == Look.Split)
        {
            // The chip that came out of the cleft.
            t.Rect(24f, Foot - 1.5f, 31f, Foot + 3f, stones.Outline);
            t.Rect(25.5f, Foot - 1.5f, 29.5f, Foot, stones.Lit);
            t.Rect(25.5f, Foot, 29.5f, Foot + 1.5f, stones.Shade);
        }
    }

    private static void Band(in Brush t, float left, float right, float top, float bottom, int i, RuinStones stones)
    {
        t.Rect(left - 1.5f, i == 0 ? top - 1.5f : top, right + 1.5f, bottom, stones.Outline);
        t.Rect(left, top, right, bottom, stones.Face);
        t.Rect(left, top, left + 4.5f, bottom, stones.Lit);
        t.Rect(right - 3f, top, right, bottom, stones.Shade);
        if (i == 0)
        {
            t.Rect(left, top, right, top + 1.5f, stones.Crest);
        }
    }

    private static void Growth(in Brush t, RuinStones stones, Look look)
    {
        switch (stones.Grows)
        {
            case RuinGrowth.Crystal:
                t.Rect(3f, Foot - 9f, 6f, Foot, stones.Growth);
                t.Rect(6f, Foot - 4.5f, 9f, Foot, stones.Growth);
                t.Rect(3f, Foot - 9f, 4.5f, Foot - 4.5f, stones.GrowthLit);
                break;
            case RuinGrowth.Silt:
                // A low bank that creeps up one corner.
                t.Rect(1.5f, Foot, 21f, Foot + 1.5f, stones.Growth);
                t.Rect(3f, Foot - 1.5f, 15f, Foot, stones.Growth);
                t.Rect(4.5f, Foot - 3f, 10.5f, Foot - 1.5f, stones.Growth);
                t.Rect(4.5f, Foot - 3f, 7.5f, Foot - 1.5f, stones.GrowthLit);
                t.Rect(9f, Foot - 1.5f, 12f, Foot, stones.GrowthLit);
                break;
            case RuinGrowth.Soot:
                t.Rect(7f, Foot - 12f, 25f, Foot, new ColorRgba(0x14, 0x0C, 0x10, 100));
                if (look != Look.Split)
                {
                    t.Rect(10.5f, Foot - 7.5f, 12f, Foot - 3f, stones.GrowthLit);
                    t.Rect(12f, Foot - 3f, 16f, Foot - 1.5f, stones.GrowthLit);
                }

                break;
            case RuinGrowth.Moss:
            default:
                // A cushion at the corner and two runners up the face.
                t.Rect(4.5f, Foot - 1.5f, 13.5f, Foot + 1.5f, stones.Growth);
                t.Rect(6f, Foot - 4.5f, 10.5f, Foot - 1.5f, stones.Growth);
                t.Rect(7.5f, Foot - 9f, 9f, Foot - 4.5f, stones.Growth);
                t.Rect(12f, Foot - 3f, 13.5f, Foot - 1.5f, stones.Growth);
                t.Rect(6f, Foot - 4.5f, 9f, Foot - 3f, stones.GrowthLit);
                t.Rect(10.5f, Foot, 13.5f, Foot + 1.5f, stones.GrowthLit);
                break;
        }
    }

    // Rectangles in the units of one tile, from its top left corner; the stone stands above it.
    private readonly record struct Brush(ChunkMeshBuilder Builder, float X, float Y, float Scale)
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
