// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.Common.Mines;
using Carbon.Desktop.Rendering.World.Underground.Motherlode;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Tower;
using Carbon.Primitives.Math;

namespace Carbon.Desktop.Rendering.World.Underground;

/// <summary>
/// What is drawn over the baked floor of an arena each frame: the glowing crack of a rift room with its sparks, and the
/// border of a tower floor, so that a new floor bakes nothing. Allocation-free.
/// </summary>
internal static class ArenaFloorEffects
{
    private const float Cell = 3f;
    public const int CrackLights = 3;
    private const int Sparks = 14;
    private const float SparkSeconds = 1.8f;
    private const float SparkRise = 36f;

    private static readonly ColorRgba s_lip = new(0x14, 0x10, 0x1E);
    private static readonly ColorRgba s_stone = new(0x6A, 0x70, 0x8A);
    private static readonly ColorRgba s_gold = new(0xC9, 0xA2, 0x4A);

    /// <summary>Draws the effects of the arena the player stands in.</summary>
    public static void Draw(
        GeometryBatch batch, in UndergroundSpot spot, int towerFloor, Vector2 player, float tileSize, List<PointLight> lights,
        float time, bool reduceMotion, bool collectLights)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(lights);
        if (spot.Place is not (UndergroundPlace.RiftRoom or UndergroundPlace.TowerArena))
        {
            return;
        }

        int spacing = TowerArenaLayout.Spacing;
        Vector2 origin = new(
            DeterministicMath.FloorDiv((int)MathF.Floor(player.X / tileSize), spacing) * spacing * tileSize,
            DeterministicMath.FloorDiv((int)MathF.Floor(player.Y / tileSize), spacing) * spacing * tileSize);
        if (spot.Place == UndergroundPlace.TowerArena)
        {
            Border(batch, origin, TowerBorder.BandOf(towerFloor), tileSize);
            return;
        }

        Crack(batch, origin, spot.Room, lights, collectLights);
        Rise(batch, origin, spot.Room, time, reduceMotion);
    }

    private static void Crack(GeometryBatch batch, Vector2 origin, int room, List<PointLight> lights, bool collectLights)
    {
        ColorRgba glow = RiftCrack.ColorOf(room);
        Vector2 start = default;
        bool wide = false;
        float run = 0f;
        for (int i = 0; i + 1 < RiftCrack.Points; i++)
        {
            Vector2 from = origin + RiftCrack.PointAt(room, i);
            Vector2 to = origin + RiftCrack.PointAt(room, i + 1);
            int steps = (int)MathF.Ceiling((to.X - from.X) / Cell);
            for (int s = 0; s < steps; s++)
            {
                Vector2 at = WildPixels.Snap(Vector2.Lerp(from, to, s / (float)steps), Cell);
                bool thick = ((i * 7) + s) % 11 < 4;
                if (run > 0f && at.Y == start.Y && thick == wide)
                {
                    run = at.X + Cell - start.X;
                    continue;
                }

                Run(batch, start, run, wide, glow);
                start = at;
                wide = thick;
                run = Cell;
            }
        }

        Run(batch, start, run, wide, glow);
        for (int i = 0; collectLights && i < CrackLights; i++)
        {
            int point = 4 + (i * 6);
            lights.Add(new PointLight(origin + RiftCrack.PointAt(room, point), 90f, glow, 0.45f, Coreless: true, Unnaming: true));
        }
    }

    // Steps of one height and one width are one stretch of the crack: its dark lip and the glow in it.
    private static void Run(GeometryBatch batch, Vector2 at, float length, bool wide, ColorRgba glow)
    {
        if (length <= 0f)
        {
            return;
        }

        batch.FillRectangle(new RectangleF(at.X, at.Y - Cell, length, Cell * (wide ? 4f : 3f)), s_lip);
        batch.FillRectangle(new RectangleF(at.X, at.Y, length, wide ? Cell * 2f : Cell), glow);
    }

    // Sparks come up out of the crack, each from its own place, and go out.
    private static void Rise(GeometryBatch batch, Vector2 origin, int room, float time, bool reduceMotion)
    {
        int count = reduceMotion ? Sparks / 2 : Sparks;
        float pace = reduceMotion ? 0.5f : 1f;
        ColorRgba glow = RiftCrack.ColorOf(room);
        for (int i = 0; i < count; i++)
        {
            float seed = AmbientAnimator.Hash01(1511u, (room * Sparks) + i);
            float turns = (time * pace / SparkSeconds) + seed;
            float age = turns % 1f;
            float along = AmbientAnimator.Hash01(1513u, (i * 31) + (int)turns) * (RiftCrack.Points - 1);
            int point = (int)along;
            Vector2 from = Vector2.Lerp(RiftCrack.PointAt(room, point), RiftCrack.PointAt(room, point + 1), along - point);
            Vector2 at = WildPixels.Snap(
                origin + from + new Vector2(MathF.Sin((age * 6f) + (seed * MathF.Tau)) * 3f, -age * SparkRise), 1.5f);
            batch.FillRectangle(new RectangleF(at.X, at.Y, 1.5f, 3f), glow with { A = (byte)(255f * (1f - age)) });
        }
    }

    // A line one tile in from the walls; each band adds to it.
    private static void Border(GeometryBatch batch, Vector2 origin, int band, float tileSize)
    {
        float from = tileSize * 0.75f;
        float side = (TowerArenaLayout.ArenaSize * tileSize) - (from * 2f);
        ColorRgba stone = band >= TowerBorder.Richest ? s_gold : s_stone;
        Frame(batch, origin + new Vector2(from, from), side, 4.5f, stone);
        if (band >= 1)
        {
            Frame(batch, origin + new Vector2(from + 9f, from + 9f), side - 18f, 1.5f, stone);
        }

        if (band >= 2)
        {
            for (int corner = 0; corner < 4; corner++)
            {
                Vector2 at = origin + new Vector2(
                    (corner & 1) == 0 ? from - 4.5f : from + side - 13.5f, (corner & 2) == 0 ? from - 4.5f : from + side - 13.5f);
                batch.FillRectangle(new RectangleF(at.X, at.Y, 18f, 18f), stone);
                batch.FillRectangle(new RectangleF(at.X + 4.5f, at.Y + 4.5f, 9f, 9f), s_lip);
            }
        }

        if (band >= 3)
        {
            for (int i = 1; i < 6; i++)
            {
                float along = from + (side * i / 6f);
                Diamond(batch, origin + new Vector2(along, from + 2.25f), stone);
                Diamond(batch, origin + new Vector2(along, from + side - 2.25f), stone);
                Diamond(batch, origin + new Vector2(from + 2.25f, along), stone);
                Diamond(batch, origin + new Vector2(from + side - 2.25f, along), stone);
            }
        }
    }

    private static void Frame(GeometryBatch batch, Vector2 at, float side, float thick, ColorRgba color)
    {
        batch.FillRectangle(new RectangleF(at.X, at.Y, side, thick), color);
        batch.FillRectangle(new RectangleF(at.X, at.Y + side - thick, side, thick), color);
        batch.FillRectangle(new RectangleF(at.X, at.Y + thick, thick, side - (thick * 2f)), color);
        batch.FillRectangle(new RectangleF(at.X + side - thick, at.Y + thick, thick, side - (thick * 2f)), color);
    }

    private static void Diamond(GeometryBatch batch, Vector2 centre, ColorRgba color)
    {
        batch.FillRectangle(new RectangleF(centre.X - 3f, centre.Y - 9f, 6f, 18f), color);
        batch.FillRectangle(new RectangleF(centre.X - 9f, centre.Y - 3f, 18f, 6f), color);
        batch.FillRectangle(new RectangleF(centre.X - 6f, centre.Y - 6f, 12f, 12f), color);
    }
}
