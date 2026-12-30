// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Maps.Environment.S2C;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Common;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World;

/// <summary>
/// A lightning strike (ADR-091) in square cells: a stepped ring on the ground that fills as the strike nears, then a
/// stepped bolt with one fork and a dashed ring that runs out from the spot. Drawn after the lighting so it reads at night.
/// Allocation-free.
/// </summary>
internal static class LightningRenderer
{
    /// <summary>The edge of one cell of a strike, in world units.</summary>
    public const float Cell = 1.5f;

    private const float BoltSeconds = 0.16f;
    private const float ShockSeconds = 0.26f;
    private const float ShockFrom = 10f;
    private const float ShockTo = 48f;
    private const float BoltHeight = 260f;
    private const float Softened = 0.35f;
    private const int Segments = 7;
    private const int RingSides = 64;

    private static readonly ColorRgba s_ring = new(255, 226, 80, 255);
    private static readonly ColorRgba s_fill = new(255, 196, 40, 70);
    private static readonly ColorRgba s_outline = new(30, 24, 8, 220);
    private static readonly ColorRgba s_core = new(0xEB, 0xF4, 0xFF, 255);
    private static readonly ColorRgba s_rim = new(0x82, 0xB4, 0xFF, 255);

    /// <summary>Draws one strike.</summary>
    /// <param name="batch">The batch to draw into.</param>
    /// <param name="strike">The strike as the client knows it.</param>
    /// <param name="tileSize">World tile edge.</param>
    /// <param name="reduceFlashes">Draw the bolt at 35 % of its alpha.</param>
    public static void Draw(GeometryBatch batch, in LightningView strike, float tileSize, bool reduceFlashes = false)
    {
        ArgumentNullException.ThrowIfNull(batch);
        Vector2 at = WildPixels.Snap(strike.Position, Cell);
        float radius = LightningWarningEvent.RadiusTiles * tileSize;
        if (strike.SecondsToStrike > 0f)
        {
            DrawWarning(batch, at, radius, 1f - Math.Clamp(strike.SecondsToStrike / LightningWarningEvent.WarningSeconds, 0f, 1f));
            return;
        }

        float age = -strike.SecondsToStrike;
        if (age < ShockSeconds)
        {
            DrawShock(batch, at, age / ShockSeconds);
        }

        if (age < BoltSeconds)
        {
            DrawBolt(batch, at, (reduceFlashes ? Softened : 1f) * (1f - (0.5f * age / BoltSeconds)));
        }
    }

    // The ring is exactly the ground the strike hurts; the fill grows towards it.
    private static void DrawWarning(GeometryBatch batch, Vector2 at, float radius, float near)
    {
        float inner = radius * near;
        int rows = (int)MathF.Ceiling(inner / (Cell * 2f));
        for (int row = -rows; row < rows; row++)
        {
            float y = (row + 0.5f) * Cell * 2f;
            if (MathF.Abs(y) < inner)
            {
                float half = MathF.Round(MathF.Sqrt((inner * inner) - (y * y)) / Cell) * Cell;
                batch.FillRectangle(new RectangleF(at.X - half, at.Y + (row * Cell * 2f), half * 2f, Cell * 2f), s_fill);
            }
        }

        DrawSteppedRing(batch, at, radius + Cell, s_outline, Cell * 3f, dashed: false);
        DrawSteppedRing(batch, at, radius, s_ring, Cell * 2f, dashed: false);
    }

    private static void DrawShock(GeometryBatch batch, Vector2 at, float age) =>
        DrawSteppedRing(batch, at, float.Lerp(ShockFrom, ShockTo, age), s_core.WithAlphaFactor(1f - (age * age)), Cell * 2f, dashed: true);

    private static void DrawSteppedRing(GeometryBatch batch, Vector2 at, float radius, ColorRgba color, float side, bool dashed)
    {
        for (int i = 0; i < RingSides; i++)
        {
            if (dashed && (i & 2) != 0)
            {
                continue;
            }

            (float sin, float cos) = MathF.SinCos(i * (MathF.Tau / RingSides));
            (float nextSin, float nextCos) = MathF.SinCos((i + 1) * (MathF.Tau / RingSides));
            Vector2 from = new(cos * radius, sin * radius);
            Vector2 to = new(nextCos * radius, nextSin * radius);
            DrawCells(batch, at + from, at + to, color, side);
        }
    }

    // A run of squares along a segment: the line of a pixel world.
    private static void DrawCells(GeometryBatch batch, Vector2 from, Vector2 to, ColorRgba color, float side)
    {
        Vector2 step = to - from;
        int count = Math.Max(1, (int)MathF.Ceiling(MathF.Max(MathF.Abs(step.X), MathF.Abs(step.Y)) / side));
        for (int i = 0; i < count; i++)
        {
            Vector2 p = WildPixels.Snap(from + (step * (i / (float)count)) - new Vector2(side * 0.5f), Cell);
            batch.FillRectangle(new RectangleF(p.X, p.Y, side, side), color);
        }
    }

    private static void DrawBolt(GeometryBatch batch, Vector2 at, float alpha)
    {
        ColorRgba rim = s_rim.WithAlphaFactor(alpha);
        ColorRgba core = s_core.WithAlphaFactor(alpha);
        DrawStroke(batch, at, rim, core, rimPass: true);
        DrawStroke(batch, at, rim, core, rimPass: false);
        batch.FillRectangle(new RectangleF(at.X - (Cell * 4f), at.Y - (Cell * 2f), Cell * 8f, Cell * 3f), rim);
        batch.FillRectangle(new RectangleF(at.X - (Cell * 2f), at.Y - Cell, Cell * 4f, Cell * 2f), core);
    }

    // The rim of the whole bolt is laid before its core, so that no rim crosses a core at a bend.
    private static void DrawStroke(GeometryBatch batch, Vector2 at, ColorRgba rim, ColorRgba core, bool rimPass)
    {
        Vector2 top = at + new Vector2(18f, -BoltHeight);
        Vector2 from = top;
        for (int i = 1; i <= Segments; i++)
        {
            Vector2 to = Vector2.Lerp(top, at, i / (float)Segments);
            if (i < Segments)
            {
                to.X += ((i % 2) == 0 ? -13f : 13f) * (1f - (i / 9f));
            }

            DrawThick(batch, from, to, rimPass ? rim : core, rimPass ? 5 : 3);
            if (i == 3)
            {
                // The fork leaves the third bend and dies in the air.
                Vector2 elbow = to + new Vector2(24f, 30f);
                DrawThick(batch, to, elbow, rimPass ? rim : core, rimPass ? 3 : 1);
                DrawThick(batch, elbow, elbow + new Vector2(8f, 34f), rimPass ? rim : core, rimPass ? 3 : 1);
            }

            from = to;
        }
    }

    // One row of cells a time down the segment, so that the bolt is a staircase of the given width.
    private static void DrawThick(GeometryBatch batch, Vector2 from, Vector2 to, ColorRgba color, int cells)
    {
        int rows = Math.Max(1, (int)MathF.Ceiling((to.Y - from.Y) / (Cell * 2f)));
        for (int i = 0; i < rows; i++)
        {
            float x = from.X + ((to.X - from.X) * ((i + 0.5f) / rows));
            float y = from.Y + ((to.Y - from.Y) * (i / (float)rows));
            Vector2 p = WildPixels.Snap(new Vector2(x - (cells * Cell * 0.5f), y), Cell);
            batch.FillRectangle(new RectangleF(p.X, p.Y, cells * Cell, Cell * 2f), color);
        }
    }
}
