// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Compiled.Rigs;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Boats;

/// <summary>What a moving boat throws up: two curls of foam at the bow and the drops falling from the blades.</summary>
internal static class BoatFoamPainter
{
    private static readonly ColorRgba s_foam = new(234, 246, 255, 235);
    private static readonly ColorRgba s_drop = new(186, 222, 255, 235);

    /// <summary>Draws the curls at the stem, each a hook of three to four cells that rolls outward and back.</summary>
    public static void DrawCurls(GeometryBatch batch, in BoatScene scene)
    {
        if (scene.Underway <= 0.4f || scene.Boarding.Rise < 1f)
        {
            return;
        }

        float px = PixelGround.Pixel(batch);
        Vector2 bow = BoatShape.Bow(in scene) + new Vector2(0f, 2f);
        Vector2 back = -scene.Heading;
        Vector2 out_ = new(-scene.Heading.Y, scene.Heading.X);
        float roll = scene.Still ? 0f : MathF.Floor(scene.Time * 8f) % 2f;
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 way = out_ * side;
            Cell(batch, px, bow + (way * px), 0, 0, s_foam);
            Cell(batch, px, bow + (way * (2f + roll) * px) + (back * px), 0, 0, s_foam);
            Cell(batch, px, bow + (way * (3f + roll) * px) + (back * 2.5f * px), 0, 0, s_foam.WithAlpha(180));
            Cell(batch, px, bow + (way * (3f + roll) * px) + (back * 4f * px), 0, 0, s_foam.WithAlpha(110));
            Cell(batch, px, bow + (way * px), 0, -1, s_foam.WithAlpha(200));
        }
    }

    /// <summary>Draws the two drops that fall from each blade as it comes out of the water.</summary>
    public static void DrawDrops(GeometryBatch batch, in BoatScene scene)
    {
        float age = BoatStroke.Drip(scene.Stroke);
        if (age < 0f || !scene.Carries || scene.Underway <= 0.4f || scene.Still || scene.Boat!.Drive != RideDrive.Oars)
        {
            return;
        }

        float px = PixelGround.Pixel(batch);

        Vector2[] blades = scene.View switch
        {
            RigView.Side => scene.Boat!.BladesSide,
            RigView.Back => scene.Boat!.BladesNorth,
            RigView.Front or _ => scene.Boat!.BladesSouth,
        };
        ColorRgba colour = s_drop.WithAlpha((byte)(s_drop.A * (1f - age)));
        for (int i = 0; i < blades.Length; i++)
        {
            Vector2 blade = scene.Hull + new Vector2(scene.Mirrored ? -blades[i].X : blades[i].X, blades[i].Y);
            Cell(batch, px, blade + new Vector2(0f, (age * age * 9f) - 3f), 0, 0, colour);
            Cell(batch, px, blade + new Vector2(2.5f, (age * age * 9f) - 6f + (age * 2f)), 0, 0, colour);
        }
    }

    private static void Cell(GeometryBatch batch, float px, Vector2 at, int column, int row, ColorRgba colour) =>
        PixelGround.Block(batch, px, (int)MathF.Round(at.X / px) + column, (int)MathF.Round(at.Y / px) + row, 1, 1, colour);
}
