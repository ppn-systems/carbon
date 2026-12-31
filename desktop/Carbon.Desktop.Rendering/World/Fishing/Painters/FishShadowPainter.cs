// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Rendering.World.Fishing.Painters;

/// <summary>
/// The shape under the water. At a bite it has one size, the fish not being known yet, and circles under the float; once
/// the catch is known its size says its rarity while it is drawn in.
/// </summary>
internal static class FishShadowPainter
{
    private const float Orbit = 9f;
    private const float Turns = 3.4f;
    private const float Below = 3f;
    private const float Away = 16f;

    private static readonly ColorRgba s_shade = new(18, 22, 40, 90);

    /// <summary>Gets the shadow's size in cells for a fish of <paramref name="rarity"/>.</summary>
    public static (int Columns, int Rows) Size(ItemRarity rarity) => rarity switch
    {
        ItemRarity.Common => (10, 4),
        ItemRarity.Uncommon => (14, 5),
        ItemRarity.Rare or ItemRarity.Epic or ItemRarity.Legendary or _ => (18, 7),
    };

    /// <summary>Draws the shadow of one moment; <paramref name="away"/> is the way from the fisher to the float.</summary>
    public static void Draw(GeometryBatch batch, in CastScene scene, Vector2 away, ItemRarity rarity)
    {
        CastBeat beat = scene.Beat;
        Vector2 under = scene.Water + new Vector2(0f, Below);
        if (beat.Moment is CastMoment.Bite or CastMoment.Fight)
        {
            float turn = scene.Still ? 0.8f : beat.Age * Turns;
            (float sin, float cos) = MathF.SinCos(turn);
            (int columns, int rows) = Size(ItemRarity.Uncommon);
            // Nose first round the circle.
            Fish(batch, under + new Vector2(cos * Orbit, sin * Orbit * 0.45f), columns, rows, sin > 0f ? 1 : -1);
        }
        else if (beat.Moment == CastMoment.Lift && beat.Progress < CastStory.BreakShare)
        {
            float left = 1f - (beat.Progress / CastStory.BreakShare);
            (int columns, int rows) = Size(rarity);
            Fish(batch, under + (away * Away * left), columns, rows, away.X > 0f ? -1 : 1);
        }
    }

    // A body with hard edges and a forked tail behind it.
    private static void Fish(GeometryBatch batch, Vector2 centre, int columns, int rows, int heading)
    {
        float px = PixelGround.Pixel(batch);
        float half = columns * px * 0.5f;
        float tail = columns * px * 0.2f;
        PixelGround.Disk(batch, centre + new Vector2(heading * tail * 0.5f, 0f), half - (tail * 0.5f), rows * px * 0.5f, s_shade);
        int tip = (int)MathF.Round((centre.X - (heading * half)) / px);
        int middle = (int)MathF.Round(centre.Y / px);
        int length = Math.Max(2, columns / 5);
        for (int i = 0; i < length; i++)
        {
            int spread = Math.Max(1, rows / 2 * (length - i) / length);
            int column = tip + (heading * i) - (heading > 0 ? 0 : 1);
            PixelGround.Block(batch, px, column, middle - spread, 1, spread * 2, s_shade);
        }
    }
}
