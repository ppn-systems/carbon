// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Compilation;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Props;

namespace Carbon.Desktop.VectorArt.Rendering.Props;

/// <summary>The marks of damage painted on a prop, the axe notch of a tree or the cracks of a rock, and the shine of ore.</summary>
internal static class PropDamage
{
    // Where the foot of a trunk lies under its origin, in world units: the height the notch marks are placed for.
    private const float TrunkFoot = 19f;
    private const float CellUnits = 1.5f;

    // The notch of an axe in whole cells, (into the trunk, down), for three quarters, half and a quarter of the health.
    private static readonly (int In, int Down)[][] s_notches =
    [
        [(0, 0), (0, 1), (1, 0)],
        [(0, -1), (0, 0), (0, 1), (1, 0), (1, 1), (2, 0)],
        [(0, -2), (0, -1), (0, 0), (0, 1), (0, 2), (1, -1), (1, 0), (1, 1), (2, 0), (2, 1), (3, 0)],
    ];

    // The cracks of a rock in whole cells from its middle: each stage adds to the one before.
    private static readonly (int X, int Y)[] s_cracks =
    [
        (0, -4), (0, -3), (1, -2), (1, -1),
        (2, 0), (2, 1), (-1, -1), (-2, 0), (-3, 0),
        (-4, 1), (-4, 2), (3, -2), (4, -2), (0, 0), (0, 1), (1, 2), (1, 3),
    ];

    private static readonly int[] s_crackCells = [4, 9, 17];
    private static readonly (int X, int Y)[] s_shine = [(-3, -4), (2, -5), (4, -2)];

    /// <summary>Gets how much damage is painted on a prop: 0 to 3, at three quarters, half and a quarter of its health.</summary>
    public static int StageOf(in MapProp prop)
    {
        float health = PropStance.HealthOf(in prop);
        return health <= 0.25f ? 3 : health <= 0.5f ? 2 : health <= 0.75f ? 1 : 0;
    }

    /// <summary>Gets where the marks of one draw go: its origin, how far it has turned, the cell of the grid and its alpha.</summary>
    public static Marks MarksAt(GeometryBatch batch, in PropStance stance, Vector2 origin, float turn, byte alpha) =>
        new(origin, turn, SnappedCell(batch.MinLineThickness, stance.Scale), alpha);

    /// <summary>Paints the axe notch of a tree or the cracks of a rock, as far as it is worn.</summary>
    /// <param name="batch">The frame's batch.</param>
    /// <param name="prop">The prop.</param>
    /// <param name="stance">How it stands.</param>
    /// <param name="art">Its art.</param>
    /// <param name="marks">Where the marks go.</param>
    /// <param name="leanOffset">How far its trunk has leaned at the height of the notch.</param>
    public static void Draw(GeometryBatch batch, in MapProp prop, in PropStance stance, CompiledPropArt art, in Marks marks, float leanOffset)
    {
        int stage = StageOf(in prop);
        if (stage == 0)
        {
            return;
        }

        if (art.IsWoody)
        {
            // A prop whose art stands higher than a trunk's (the cactus, foot at its origin) is notched higher.
            float lift = prop.StandsOnOrigin ? MathF.Min(0f, (stance.Body.Foot * stance.Scale) - TrunkFoot) : 0f;
            DrawAxeNotch(batch, in marks, 10f * stance.Scale, new Vector2(leanOffset, lift), stage, stance.Seed);
        }
        else if (prop.Category == PropCategory.Mineral)
        {
            DrawRockCracks(batch, in marks, stage, stance.Seed, art.IsIcy);
        }
    }

    /// <summary>Paints the glint of a struck vein.</summary>
    public static void DrawShine(GeometryBatch batch, in Marks marks, float strength)
    {
        ColorRgba glint = new(255, 248, 220, (byte)(255f * Math.Clamp(strength, 0f, 1f)));
        foreach ((int x, int y) in s_shine)
        {
            DrawCell(batch, in marks, new Vector2(x, y) * marks.Cell, glint);
        }
    }

    // A cell of the damage drawn on a prop: whole art pixels, larger on a larger prop.
    private static float SnappedCell(float pixel, float scale)
    {
        float grid = pixel > 0f ? pixel : CellUnits;
        return MathF.Max(1f, MathF.Round(CellUnits * MathF.Max(1f, scale) / grid)) * grid;
    }

    // A square of the grid at an offset from the prop's origin; the offset turns with a prop that is going over.
    private static void DrawCell(GeometryBatch batch, in Marks marks, Vector2 offset, ColorRgba color)
    {
        Vector2 at = marks.Origin + RigTilt.Rotate(offset, marks.Turn);
        float cell = marks.Cell;
        batch.FillRectangle(
            new RectangleF(MathF.Round(at.X / cell) * cell, MathF.Round(at.Y / cell) * cell, cell, cell),
            color.WithAlpha((byte)(color.A * marks.Alpha / 255)));
    }

    private static void DrawAxeNotch(GeometryBatch batch, in Marks marks, float trunkWidth, Vector2 shift, int stage, uint h)
    {
        float side = (h & 1u) == 0 ? 1f : -1f;
        float cell = marks.Cell;
        Vector2 mouth = new((shift.X * 0.4f) + (side * trunkWidth * 0.48f) - (side > 0f ? cell : 0f), 4f + shift.Y);
        ColorRgba heartwood = new(226, 188, 138, 255);
        ColorRgba crease = new(78, 44, 22, 255);
        (int In, int Down)[] cells = s_notches[stage - 1];
        foreach ((int inward, int down) in cells)
        {
            // The deepest cell of each row is in shadow.
            bool deepest = Array.IndexOf(cells, (inward + 1, down)) < 0;
            DrawCell(batch, in marks, mouth + (new Vector2(-side * inward, down) * cell), deepest ? crease : heartwood);
        }

        for (int i = 0; i <= stage; i++)
        {
            float dx = side * (4f + (VectorArtHash.Hash01(h, 210 + i) * 10f));
            float dy = 13f + (VectorArtHash.Hash01(h, 220 + i) * 5f);
            DrawCell(batch, in marks, new Vector2(dx, dy + shift.Y), heartwood);
        }
    }

    private static void DrawRockCracks(GeometryBatch batch, in Marks marks, int stage, uint h, bool icy)
    {
        float side = (h & 1u) == 0 ? 1f : -1f;
        ColorRgba crack = icy ? new ColorRgba(240, 249, 255, 235) : new ColorRgba(20, 24, 36, 235);
        ColorRgba bevel = icy ? new ColorRgba(56, 189, 248, 175) : new ColorRgba(203, 213, 225, 130);
        for (int i = 0; i < s_crackCells[stage - 1]; i++)
        {
            (int x, int y) = s_cracks[i];
            DrawCell(batch, in marks, new Vector2((side * x) + 1f, y) * marks.Cell, bevel);
            DrawCell(batch, in marks, new Vector2(side * x, y) * marks.Cell, crack);
        }
    }

    /// <summary>Where the marks of damage are painted.</summary>
    internal readonly record struct Marks(Vector2 Origin, float Turn, float Cell, byte Alpha);
}
