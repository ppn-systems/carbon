// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Structures.Lighting;

/// <summary>
/// Every fire of the world as rows of whole cells in three pictures of 90 ms each, from the outside in deep orange to the
/// pale core, with the smoke and the embers that rise from a fire. A picture is a few rectangles painted over each other.
/// Allocation-free.
/// </summary>
internal static class PixelFlame
{
    /// <summary>How long one picture of a flame stands.</summary>
    public const float PictureSeconds = 0.09f;

    /// <summary>How many pictures a flame has.</summary>
    public const int Pictures = 3;

    private const float LowShare = 0.7f;
    private const float SmokeSeconds = 1.6f;
    private const float SmokeRise = 18f;
    private const float EmberSeconds = 0.9f;
    private const float EmberRise = 20f;

    // Where a camp fire's plume leaves its flame, in cells above the foot.
    private const float SmokeFromCells = 15f;
    private const float EmbersFromCells = 12f;
    private const float EmberShift = 0.3f;

    private static readonly ColorRgba s_smoke = new(0x94, 0xA3, 0xB8, 60);
    private static readonly ColorRgba s_ember = new(0xFD, 0xE0, 0x47);

    private static readonly FlameBlock[][] s_campfire =
    [
        [
            new(2, 15, 6, 1, 0), new(1, 14, 8, 1, 0), new(0, 10, 10, 4, 0), new(1, 8, 8, 2, 0), new(2, 6, 6, 2, 0),
            new(3, 4, 4, 2, 0), new(4, 2, 2, 2, 0), new(4, 0, 1, 2, 0), new(7, 3, 1, 2, 0), new(2, 10, 6, 5, 1),
            new(3, 8, 4, 2, 1), new(4, 5, 2, 3, 1), new(4, 3, 1, 2, 1), new(1, 11, 1, 3, 1), new(3, 11, 4, 4, 2),
            new(4, 9, 2, 2, 2), new(4, 7, 1, 2, 2), new(4, 12, 2, 3, 3), new(3, 13, 1, 2, 3), new(6, 13, 1, 1, 3),
        ],
        [
            new(2, 15, 6, 1, 0), new(1, 14, 8, 1, 0), new(0, 10, 10, 4, 0), new(1, 8, 8, 2, 0), new(2, 6, 6, 2, 0),
            new(3, 4, 4, 2, 0), new(5, 2, 2, 2, 0), new(6, 0, 1, 2, 0), new(2, 4, 1, 2, 0), new(2, 10, 6, 5, 1),
            new(3, 8, 5, 2, 1), new(4, 6, 3, 2, 1), new(5, 3, 1, 3, 1), new(8, 11, 1, 3, 1), new(3, 11, 4, 4, 2),
            new(4, 9, 3, 2, 2), new(5, 7, 1, 2, 2), new(4, 12, 2, 3, 3), new(6, 13, 1, 2, 3), new(3, 13, 1, 1, 3),
        ],
        [
            new(2, 15, 6, 1, 0), new(1, 14, 8, 1, 0), new(0, 10, 10, 4, 0), new(1, 8, 8, 2, 0), new(2, 6, 6, 2, 0),
            new(3, 3, 4, 3, 0), new(3, 1, 2, 2, 0), new(3, 0, 1, 1, 0), new(7, 4, 1, 2, 0), new(2, 10, 6, 5, 1),
            new(2, 8, 5, 2, 1), new(3, 5, 3, 3, 1), new(4, 3, 1, 2, 1), new(1, 11, 1, 3, 1), new(3, 11, 4, 4, 2),
            new(3, 9, 3, 2, 2), new(4, 6, 1, 3, 2), new(4, 11, 2, 4, 3), new(3, 13, 1, 2, 3), new(6, 13, 1, 2, 3),
        ],
    ];

    private static readonly FlameBlock[][] s_torch =
    [
        [
            new(1, 7, 3, 1, 0), new(0, 3, 5, 4, 0), new(1, 1, 2, 2, 0), new(2, 0, 1, 1, 0), new(1, 3, 3, 4, 1),
            new(2, 2, 1, 1, 1), new(1, 5, 3, 2, 2), new(2, 4, 1, 1, 2), new(2, 5, 1, 2, 3),
        ],
        [
            new(1, 7, 3, 1, 0), new(0, 3, 5, 4, 0), new(2, 1, 2, 2, 0), new(3, 0, 1, 1, 0), new(1, 3, 3, 4, 1),
            new(2, 2, 1, 1, 1), new(1, 5, 3, 2, 2), new(3, 4, 1, 1, 2), new(2, 5, 1, 2, 3),
        ],
        [
            new(1, 7, 3, 1, 0), new(0, 3, 5, 4, 0), new(1, 2, 3, 1, 0), new(1, 0, 1, 2, 0), new(1, 3, 3, 4, 1),
            new(1, 2, 1, 1, 1), new(1, 5, 3, 2, 2), new(2, 4, 1, 1, 2), new(2, 5, 1, 2, 3),
        ],
    ];

    private static readonly FlameBlock[][] s_hearth =
    [
        [
            new(0, 2, 6, 2, 0), new(1, 1, 1, 1, 0), new(3, 0, 1, 2, 0), new(1, 2, 4, 2, 1), new(3, 1, 1, 1, 1),
            new(2, 2, 2, 2, 2), new(2, 3, 2, 1, 3),
        ],
        [
            new(0, 2, 6, 2, 0), new(4, 1, 1, 1, 0), new(2, 0, 1, 2, 0), new(1, 2, 4, 2, 1), new(2, 1, 1, 1, 1),
            new(2, 2, 2, 2, 2), new(2, 3, 2, 1, 3),
        ],
        [
            new(0, 2, 6, 2, 0), new(1, 0, 1, 2, 0), new(4, 0, 1, 2, 0), new(1, 2, 4, 2, 1), new(2, 1, 2, 1, 1),
            new(2, 2, 2, 2, 2), new(2, 3, 2, 1, 3),
        ],
    ];

    private static readonly FlameBlock[][] s_riftTorch =
    [
        [
            new(1, 11, 6, 1, 0), new(0, 8, 8, 3, 0), new(1, 5, 6, 3, 0), new(2, 3, 3, 2, 0), new(3, 0, 1, 3, 0),
            new(1, 8, 6, 3, 1), new(3, 4, 2, 4, 1), new(2, 9, 4, 3, 2), new(3, 8, 2, 3, 3),
        ],
        [
            new(1, 11, 6, 1, 0), new(0, 8, 8, 3, 0), new(1, 5, 6, 3, 0), new(3, 3, 3, 2, 0), new(4, 0, 1, 3, 0),
            new(1, 8, 6, 3, 1), new(3, 4, 2, 4, 1), new(2, 9, 4, 3, 2), new(3, 9, 2, 2, 3),
        ],
        [
            new(1, 11, 6, 1, 0), new(0, 8, 8, 3, 0), new(1, 5, 6, 3, 0), new(2, 3, 3, 2, 0), new(2, 1, 1, 2, 0),
            new(1, 8, 6, 3, 1), new(2, 4, 2, 4, 1), new(2, 9, 4, 3, 2), new(3, 8, 2, 3, 3),
        ],
    ];

    /// <summary>Gets the width and height of a fire in cells.</summary>
    public static (int Columns, int Rows) SizeOf(FlameShape shape) => shape switch
    {
        FlameShape.Campfire => (10, 16),
        FlameShape.Torch => (5, 8),
        FlameShape.RiftTorch => (8, 12),
        FlameShape.Hearth or _ => (6, 4),
    };

    /// <summary>
    /// Gets the picture a fire shows: each place runs its own cycle, and a still fire shows the first one.
    /// </summary>
    public static int PictureAt(float time, float seed, bool still) =>
        still ? 0 : (int)((time / PictureSeconds) + (seed * Pictures)) % Pictures;

    /// <summary>Draws one fire.</summary>
    /// <param name="batch">The batch to draw into.</param>
    /// <param name="shape">Which fire.</param>
    /// <param name="foot">The middle of its lower edge.</param>
    /// <param name="cell">The edge of one cell.</param>
    /// <param name="picture">Which of the pictures (<see cref="PictureAt"/>).</param>
    /// <param name="lean">The tip leans one cell downwind (east).</param>
    /// <param name="low">The flame burns 30 % lower, as in the rain.</param>
    public static void Draw(GeometryBatch batch, FlameShape shape, Vector2 foot, float cell, int picture, bool lean, bool low) =>
        Draw(batch, shape, foot, cell, picture, lean, low, FlamePalette.Colors);

    /// <summary>Draws one fire in colours of its own, from the outside in to the core.</summary>
    public static void Draw(
        GeometryBatch batch, FlameShape shape, Vector2 foot, float cell, int picture, bool lean, bool low,
        ReadOnlySpan<ColorRgba> layers)
    {
        ArgumentNullException.ThrowIfNull(batch);
        (int columns, int rows) = SizeOf(shape);
        FlameBlock[] blocks = PicturesOf(shape)[picture % Pictures];
        int height = low ? Scaled(rows) : rows;
        Vector2 origin = WildPixels.Snap(new Vector2(foot.X - (columns * cell * 0.5f), foot.Y - (height * cell)), cell);
        for (int i = 0; i < blocks.Length; i++)
        {
            FlameBlock block = blocks[i];
            int column = lean && block.Row < rows / 3 ? block.Column + 1 : block.Column;
            int top = low ? Scaled(block.Row) : block.Row;
            int bottom = low ? Scaled(block.Row + block.Rows) : block.Row + block.Rows;
            if (bottom > top)
            {
                WildPixels.Block(batch, origin, column, top, block.Columns, bottom - top, layers[block.Layer], cell);
            }
        }
    }

    /// <summary>
    /// Draws the smoke of a fire: three squares of 2 to 3 cells that rise 18 units in 1.6 s, are carried east by the wind
    /// and fade.
    /// </summary>
    public static void DrawSmoke(GeometryBatch batch, Vector2 from, float cell, float time, float seed, in WindField wind)
    {
        ArgumentNullException.ThrowIfNull(batch);
        for (int i = 0; i < 3; i++)
        {
            float age = AmbientAnimator.Frac((time / SmokeSeconds) + (i / 3f) + seed);
            float sway = MathF.Sin((age * 5f) + i + (seed * MathF.Tau)) * 2.5f;
            float side = cell * (age < 0.5f ? 2f : 3f);
            float drift = SmokeDrift.Of(in wind, from, age * SmokeSeconds);
            Vector2 at = WildPixels.Snap(from + new Vector2(sway + drift - (side * 0.5f), (-age * SmokeRise) - side), cell);
            batch.FillRectangle(new RectangleF(at.X, at.Y, side, side), s_smoke.WithAlphaFactor(1f - age));
        }
    }

    /// <summary>Draws what rises from a camp fire whose foot is at <paramref name="foot"/>: smoke at its tip, embers below it.</summary>
    public static void DrawPlume(GeometryBatch batch, Vector2 foot, float cell, float time, float seed, in WindField wind)
    {
        DrawSmoke(batch, foot - new Vector2(0f, cell * SmokeFromCells), cell, time, seed, in wind);
        DrawEmbers(batch, foot - new Vector2(0f, cell * EmbersFromCells), cell, time, seed + EmberShift, in wind);
    }

    // The two embers that fly up from a camp fire.
    private static void DrawEmbers(GeometryBatch batch, Vector2 from, float cell, float time, float seed, in WindField wind)
    {
        ArgumentNullException.ThrowIfNull(batch);
        for (int i = 0; i < 2; i++)
        {
            float age = AmbientAnimator.Frac((time / EmberSeconds) + (i * 0.5f) + seed);
            float sway = MathF.Sin((age * 9f) + (i * 2f) + (seed * MathF.Tau)) * 5f;
            Vector2 at = WildPixels.Snap(from + new Vector2(sway + SmokeDrift.Of(in wind, from, age * EmberSeconds), -age * EmberRise), cell);
            batch.FillRectangle(new RectangleF(at.X, at.Y, cell, cell), s_ember.WithAlphaFactor(1f - (age * age)));
        }
    }

    private static int Scaled(int rows) => (int)((rows * LowShare) + 0.5f);

    private static FlameBlock[][] PicturesOf(FlameShape shape) => shape switch
    {
        FlameShape.Campfire => s_campfire,
        FlameShape.Torch => s_torch,
        FlameShape.RiftTorch => s_riftTorch,
        FlameShape.Hearth or _ => s_hearth,
    };
}
