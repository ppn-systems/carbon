// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Rendering.Cells;
using Carbon.App.Rendering.Common.Mines;
using Carbon.App.Rendering.World.Terrain.Underground;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Landmarks.Places;
using Carbon.Maps.Streaming;
using Carbon.Maps.Underworld;

namespace Carbon.App.Rendering.World.Structures.Bakers;

/// <summary>
/// Paints the floor of a ruin of the underworld from its site, no structure: worn slabs that run towards the fire, a kerb
/// along the walls, a path from the opening, rings round the bowl of a temple and the court of a great one; a camp has
/// trodden earth and a ring of ash. Everything is a function of the world, so each tile draws its own part.
/// </summary>
internal static class RuinFloorBaker
{
    // A slab is one or two cells of half a tile, laid along the way to the fire.
    private const float Cell = 16f;
    private const float Joint = 1.5f;
    private const float CourtRadius = 6f * 32f;
    private const uint SlabSalt = 401u;
    private const uint FallSalt = 409u;
    private const uint EdgeSalt = 419u;

    private static readonly ColorRgba s_earth = new(0x42, 0x36, 0x30, 255);
    private static readonly ColorRgba s_earthOther = new(0x4A, 0x3D, 0x35, 255);
    private static readonly ColorRgba s_ash = new(0x70, 0x6C, 0x70, 255);
    private static readonly ColorRgba s_char = new(0x1C, 0x17, 0x1B, 255);

    /// <summary>Paints what the tile has of a ruin's floor.</summary>
    public static void Bake(ChunkMeshBuilder builder, int wtx, int wty, ChunkWorld2D world, float tileSize)
    {
        if (!RuinSpot.TryFind(world, wtx, wty, out RuinSpot ruin))
        {
            return;
        }

        TileCanvas canvas = new(builder, wtx, wty, tileSize);
        if (ruin.Sites.Kind == PlaceKind.MinersCamp)
        {
            Camp(in canvas, in ruin);
            return;
        }

        if (ruin.HasFloor(wtx, wty))
        {
            Paving(in canvas, in ruin);
            Kerb(in canvas, in ruin);
            if (ruin.Sites.Kind == PlaceKind.RootTemple)
            {
                Ring(in canvas, in ruin, 2.1f * 32f);
                Ring(in canvas, in ruin, 3.1f * 32f);
            }
            else if (ruin.Sites.Kind == PlaceKind.GreatTemple)
            {
                Court(in canvas, in ruin);
            }
        }
        else if (NearFloor(in ruin, wtx, wty))
        {
            Edge(in canvas, in ruin);
        }

        Fallen(in canvas, in ruin, world);
    }

    private static void Paving(in TileCanvas canvas, in RuinSpot ruin)
    {
        RuinStones stones = ruin.Stones;
        canvas.Local(0f, 0f, TileCanvas.Side, TileCanvas.Side, Mix(stones.Seam, s_char, 0.2f));
        bool path = OnPath(in ruin, canvas.TileX, canvas.TileY);
        for (int j = 0; j < 2; j++)
        {
            for (int i = 0; i < 2; i++)
            {
                Slab(in canvas, in ruin, (canvas.TileX * 2) + i, (canvas.TileY * 2) + j, path);
            }
        }
    }

    // One cell of a slab. Two cells of a pair share it: the pair lies along x beside the fire and along y before it.
    private static void Slab(in TileCanvas canvas, in RuinSpot ruin, int cx, int cy, bool path)
    {
        RuinStones stones = ruin.Stones;
        int dx = cx - (ruin.Plan.FocusX * 2);
        int dy = cy - (ruin.Plan.FocusY * 2);
        bool along = Math.Abs((2 * dx) - 1) >= Math.Abs((2 * dy) - 1);

        // The pairs of neighbouring rows are shifted by a cell, as laid stones are.
        int run = along ? dx + (dy & 1) : dy + (dx & 1);
        int pair = run >> 1;
        int lane = along ? dy : dx;
        uint hash = CellHash.Of(along ? pair : lane, along ? lane : pair, SlabSalt + (along ? 0u : 1u));
        bool whole = (hash & 7u) < 6u;
        if (!whole)
        {
            hash = CellHash.Of(cx, cy, SlabSalt + 2u);
        }

        float x = cx * Cell;
        float y = cy * Cell;
        if (!path && hash % 13u == 0u)
        {
            // A missing slab: the earth under it and a chip of the stone.
            canvas.Fill(x, y, x + Cell, y + Cell, s_earth);
            canvas.Fill(x + 4.5f, y + 7.5f, x + 9f, y + 10.5f, stones.Shade);
            return;
        }

        ColorRgba tone = path
            ? Mix(stones.Seam, stones.Shade, 0.85f)
            : Mix(stones.Seam, stones.Shade, 0.3f + ((hash >> 5) % 3u * 0.1f));
        bool joinsBack = whole && (run & 1) != 0;
        bool joinsOn = whole && (run & 1) == 0;
        float left = x + (along && joinsBack ? 0f : Joint);
        float top = y + (!along && joinsBack ? 0f : Joint);
        float right = x + Cell + (along && joinsOn ? Joint : 0f);
        float bottom = y + Cell + (!along && joinsOn ? Joint : 0f);
        canvas.Fill(left, top, right, bottom, tone);
        if ((hash >> 9) % 3u == 0u && !(!along && joinsBack))
        {
            canvas.Fill(left, top, right, top + Joint, Mix(tone, stones.Lit, 0.18f));
        }

        if (hash % 11u == 3u)
        {
            canvas.Fill(x + 4.5f, y + 4.5f, x + 7.5f, y + 9f, stones.Seam);
            canvas.Fill(x + 7.5f, y + 9f, x + 12f, y + 10.5f, stones.Seam);
        }
    }

    // The long dark stones along the walls.
    private static void Kerb(in TileCanvas canvas, in RuinSpot ruin)
    {
        ColorRgba stone = Mix(ruin.Stones.Seam, ruin.Stones.Band, 0.4f);
        int tx = canvas.TileX;
        int ty = canvas.TileY;
        if (!ruin.HasFloor(tx, ty - 1))
        {
            canvas.Local(0f, 0f, 32f, 6f, stone);
            canvas.Local(15f, 0f, Joint, 6f, ruin.Stones.Seam);
        }

        if (!ruin.HasFloor(tx, ty + 1))
        {
            canvas.Local(0f, 26f, 32f, 6f, stone);
            canvas.Local(9f, 26f, Joint, 6f, ruin.Stones.Seam);
        }

        if (!ruin.HasFloor(tx - 1, ty))
        {
            canvas.Local(0f, 0f, 6f, 32f, stone);
            canvas.Local(0f, 21f, 6f, Joint, ruin.Stones.Seam);
        }

        if (!ruin.HasFloor(tx + 1, ty))
        {
            canvas.Local(26f, 0f, 6f, 32f, stone);
            canvas.Local(26f, 12f, 6f, Joint, ruin.Stones.Seam);
        }
    }

    // Loose slabs beyond the walls, so that the floor breaks up instead of ending on a line.
    private static void Edge(in TileCanvas canvas, in RuinSpot ruin)
    {
        for (int j = 0; j < 2; j++)
        {
            for (int i = 0; i < 2; i++)
            {
                int cx = (canvas.TileX * 2) + i;
                int cy = (canvas.TileY * 2) + j;
                uint hash = CellHash.Of(cx, cy, EdgeSalt);
                bool near = ruin.HasFloor(canvas.TileX + (i == 0 ? -1 : 1), canvas.TileY) ||
                    ruin.HasFloor(canvas.TileX, canvas.TileY + (j == 0 ? -1 : 1));
                if (hash % 100u >= (near ? 45u : 5u))
                {
                    continue;
                }

                float x = (cx * Cell) + ((hash >> 8) % 3u * Joint);
                float y = (cy * Cell) + ((hash >> 12) % 3u * Joint);
                float size = 9f + ((hash >> 16) % 3u * Joint);
                canvas.Fill(x, y, x + size, y + size - 1.5f, Mix(ruin.Stones.Seam, ruin.Stones.Shade, 0.45f));
            }
        }
    }

    // A ring cut in the floor about the bowl, in blocks of four units, joined along a row.
    private static void Ring(in TileCanvas canvas, in RuinSpot ruin, float radius)
    {
        const float Block = 4f;
        float fx = (ruin.Plan.FocusX * 32f) + 16f;
        float fy = (ruin.Plan.FocusY * 32f) + 16f;
        float nearX = Math.Clamp(fx, canvas.Left, canvas.Left + 32f) - fx;
        float nearY = Math.Clamp(fy, canvas.Top, canvas.Top + 32f) - fy;
        float farX = MathF.Max(MathF.Abs(canvas.Left - fx), MathF.Abs(canvas.Left + 32f - fx));
        float farY = MathF.Max(MathF.Abs(canvas.Top - fy), MathF.Abs(canvas.Top + 32f - fy));
        if ((nearX * nearX) + (nearY * nearY) > (radius + 4f) * (radius + 4f) ||
            (farX * farX) + (farY * farY) < (radius - 4f) * (radius - 4f))
        {
            return;
        }

        for (int j = 0; j < 8; j++)
        {
            float y = canvas.Top + (j * Block);
            float dy = y + 2f - fy;
            float from = -1f;
            for (int i = 0; i <= 8; i++)
            {
                float x = canvas.Left + (i * Block);
                float dx = x + 2f - fx;
                bool on = i < 8 && MathF.Abs(MathF.Sqrt((dx * dx) + (dy * dy)) - radius) < 2.6f;
                if (on && from < 0f)
                {
                    from = x;
                }
                else if (!on && from >= 0f)
                {
                    canvas.Fill(from, y, x, y + Block, ruin.Stones.Seam);
                    canvas.Fill(from, y + Block, x, y + Block + Joint, Mix(ruin.Stones.Face, ruin.Stones.Lit, 0.5f));
                    from = -1f;
                }
            }
        }
    }

    // The round court of a great temple: two cut rings and the Root Flame between them.
    private static void Court(in TileCanvas canvas, in RuinSpot ruin)
    {
        Ring(in canvas, in ruin, CourtRadius - 16f);
        Ring(in canvas, in ruin, 2.6f * 32f);
        RootFlame(in canvas, (ruin.Plan.FocusX * 32f) + 16f, (ruin.Plan.FocusY * 32f) + 16f, 3f, ruin.Stones.Seam);
    }

    /// <summary>A drop-shaped flame over three crossing roots, cut as a dark groove; <paramref name="unit"/> is one of its cells.</summary>
    internal static void RootFlame(in TileCanvas canvas, float x, float y, float unit, ColorRgba groove)
    {
        // The flame: its tip, its two flanks and the round foot.
        Cut(in canvas, x, y, unit, -1, -14, 2, 3, groove);
        Cut(in canvas, x, y, unit, -3, -11, 2, 3, groove);
        Cut(in canvas, x, y, unit, 1, -11, 2, 3, groove);
        Cut(in canvas, x, y, unit, -5, -8, 2, 3, groove);
        Cut(in canvas, x, y, unit, 3, -8, 2, 3, groove);
        Cut(in canvas, x, y, unit, -6, -5, 2, 5, groove);
        Cut(in canvas, x, y, unit, 4, -5, 2, 5, groove);
        Cut(in canvas, x, y, unit, -5, 0, 2, 2, groove);
        Cut(in canvas, x, y, unit, 3, 0, 2, 2, groove);
        Cut(in canvas, x, y, unit, -3, 2, 6, 2, groove);
        Cut(in canvas, x, y, unit, -1, -6, 2, 4, groove);

        // Three roots under it that cross one another.
        for (int step = 0; step < 8; step++)
        {
            Cut(in canvas, x, y, unit, -9 + (2 * step), 5 + step, 3, 2, groove);
            Cut(in canvas, x, y, unit, 6 - (2 * step), 5 + step, 3, 2, groove);
        }

        Cut(in canvas, x, y, unit, -1, 4, 2, 11, groove);
    }

    private static void Cut(in TileCanvas canvas, float x, float y, float unit, int left, int top, int wide, int high, ColorRgba color) =>
        canvas.Fill(x + (left * unit), y + (top * unit), x + ((left + wide) * unit), y + ((top + high) * unit), color);

    // Each building fell once, to one side: its blocks lie along that side, within and without.
    private static void Fallen(in TileCanvas canvas, in RuinSpot ruin, ChunkWorld2D world)
    {
        RuinPlan plan = ruin.Plan;
        int x = canvas.TileX;
        int y = canvas.TileY;
        int past = plan.Fallen switch
        {
            RuinSide.North => plan.Top - y,
            RuinSide.South => y - (plan.Top + plan.Height - 1),
            RuinSide.West => plan.Left - x,
            RuinSide.East or _ => x - (plan.Left + plan.Width - 1),
        };
        bool within = plan.Fallen is RuinSide.North or RuinSide.South
            ? x >= plan.Left && x < plan.Left + plan.Width
            : y >= plan.Top && y < plan.Top + plan.Height;
        uint hash = CellHash.Of(x, y, FallSalt);
        if (!within || past < -1 || past > 1 || hash % 100u >= (past == 1 ? 55u : 25u) || world.Buildings.TryGetStructure(x, y, out _))
        {
            return;
        }

        int count = 2 + (int)((hash >> 8) % 2u);
        for (int i = 0; i < count; i++)
        {
            uint part = CellHash.Of(x + (i * 7), y - (i * 3), FallSalt + 1u);
            float bx = canvas.Left + 1.5f + (part % 12u * Joint);
            float by = canvas.Top + 3f + (i * 9f) + ((part >> 8) % 3u * Joint);
            Block(in canvas, bx, by, 9f + ((part >> 12) % 3u * 3f), 6f + ((part >> 16) % 2u * 3f), ruin.Stones);
        }
    }

    // A tumbled block: its shade on the ground, its lit top and its face.
    private static void Block(in TileCanvas canvas, float x, float y, float w, float h, RuinStones stones)
    {
        canvas.Fill(x + 3f, y + h, x + w + 4.5f, y + h + 3f, s_char);
        canvas.Fill(x - Joint, y - Joint, x + w + Joint, y + h + Joint, stones.Outline);
        canvas.Fill(x, y, x + w, y + h, stones.Shade);
        canvas.Fill(x, y, x + w, y + h - 3f, stones.Face);
        canvas.Fill(x, y, x + w - 3f, y + Joint, stones.Crest);
    }

    // Trodden earth round the fire of a camp, its edge worn ragged, and a ring of ash.
    private static void Camp(in TileCanvas canvas, in RuinSpot ruin)
    {
        const float Block = 8f;
        float fx = (ruin.Plan.FocusX * 32f) + 16f;
        float fy = (ruin.Plan.FocusY * 32f) + 16f;
        float radiusX = ruin.Plan.Width * 16f;
        float radiusY = ruin.Plan.Height * 16f;
        for (int j = 0; j < 4; j++)
        {
            float y = canvas.Top + (j * Block);
            for (int i = 0; i < 4; i++)
            {
                float x = canvas.Left + (i * Block);
                float dx = (x + 4f - fx) / radiusX;
                float dy = (y + 4f - fy) / radiusY;
                uint grain = CellHash.Of((int)(x / Block), (int)(y / Block), EdgeSalt);
                uint patch = CellHash.Of((int)(x / 24f), (int)(y / 24f), EdgeSalt + 1u);
                if ((dx * dx) + (dy * dy) + (patch % 5u * 0.08f) + (grain % 3u * 0.04f) < 1f)
                {
                    canvas.Fill(x, y, x + Block, y + Block, patch % 2u == 0u ? s_earth : s_earthOther);
                }

                float from = MathF.Sqrt(((x + 4f - fx) * (x + 4f - fx)) + ((y + 4f - fy) * (y + 4f - fy)));
                if (from < 34f && from > 18f && grain % 4u != 0u)
                {
                    canvas.Fill(x, y, x + 6f, y + 4.5f, grain % 5u == 0u ? s_char : s_ash);
                }
            }
        }
    }

    private static bool NearFloor(in RuinSpot ruin, int x, int y)
    {
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if (ruin.HasFloor(x + dx, y + dy))
                {
                    return true;
                }
            }
        }

        return false;
    }

    // From the opening straight in, then across to the fire.
    private static bool OnPath(in RuinSpot ruin, int x, int y)
    {
        RuinPlan plan = ruin.Plan;
        return ruin.Sites.Kind != PlaceKind.GreatTemple &&
            ((x == plan.OpeningX && y >= Math.Min(plan.OpeningY, plan.FocusY) && y <= Math.Max(plan.OpeningY, plan.FocusY)) ||
                (y == plan.FocusY && x >= Math.Min(plan.OpeningX, plan.FocusX) && x <= Math.Max(plan.OpeningX, plan.FocusX)));
    }

    private static ColorRgba Mix(ColorRgba a, ColorRgba b, float t) => new(
        (byte)(a.R + ((b.R - a.R) * t)), (byte)(a.G + ((b.G - a.G) * t)), (byte)(a.B + ((b.B - a.B) * t)), 255);
}
