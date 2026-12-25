// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using Silk.NET.OpenGL;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Capture;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Rendering.World.Fishing;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Windowing.Abstractions;

namespace Carbon.ScreenshotTool;

/// <summary>
/// Film page of the rod and the float (<c>fishing.bmp</c> from <c>--showcase</c>): each rod at rest, then the float's
/// life in four facings. The pictures come from the choreography and the presenter the world uses.
/// </summary>
internal static class FishingFilmstrip
{
    private const float Zoom = 2f;
    private const float ArtPixel = 1.5f;
    private const float Tile = 8f;
    private const float Column = 180f;
    private const float Row = 138f;
    private const float FirstX = 90f;
    private const float FirstY = 150f;
    private const uint Minnow = 374U;
    private const uint IronRod = 372U;

    private static readonly uint[] s_rods = [371U, IronRod, 373U];

    private static readonly (string Label, Direction8 Direction)[] s_rows =
        [("east", Direction8.East), ("west", Direction8.West), ("north", Direction8.North), ("south", Direction8.South)];

    // Each column: the phase the server last said, the seconds since, and whether it is the Low path.
    private static readonly (string Label, FishingPhase Phase, float Age, bool Detailed)[] s_columns =
    [
        ("cast", FishingPhase.Waiting, 0.12f, true),
        ("wait", FishingPhase.Waiting, 2.6f, true),
        ("bite", FishingPhase.Bite, 0.1f, true),
        ("catch", FishingPhase.Caught, 0.17f, true),
        ("wound in", FishingPhase.Missed, 0.08f, true),
        ("low", FishingPhase.Waiting, 2.6f, false),
    ];

    /// <summary>Renders the page into <paramref name="outputDir"/>.</summary>
    public static void Render(IGameWindow window, GeometryBatch geom, SpriteBatch sprites, BitmapFont font, VectorArtLibrary art, Matrix4x4 ortho, string outputDir)
    {
        if (art.DefaultCharacterRig is not { } hero)
        {
            return;
        }

        window.Device.SetClearColor(new Vector4(0.22f, 0.52f, 0.64f, 1.0f));
        window.Device.Clear(ClearBufferMask.ColorBufferBit);
        geom.MinLineThickness = ArtPixel;
        geom.Begin(Matrix4x4.CreateScale(Zoom, Zoom, 1f) * ortho);
        for (int row = 0; row < s_rows.Length; row++)
        {
            Direction8 direction = s_rows[row].Direction;
            if (art.TryGetItem(IronRod, out CompiledItemVectorArt? iron))
            {
                _ = Figure(geom, art, hero, iron, FootAt(0, row), direction, "idle", null, null);
                for (int col = 0; col < s_columns.Length; col++)
                {
                    geom.MinLineThickness = s_columns[col].Detailed ? ArtPixel : 0f;
                    Cast(geom, art, hero, iron, FootAt(1 + col, row), direction, s_columns[col].Phase, s_columns[col].Age);
                }

                geom.MinLineThickness = ArtPixel;
            }
        }

        for (int i = 0; i < s_rods.Length; i++)
        {
            if (art.TryGetItem(s_rods[i], out CompiledItemVectorArt? rod))
            {
                _ = Figure(geom, art, hero, rod, FootAt(i, s_rows.Length), Direction8.South, "idle", null, null);
            }
        }

        geom.End();
        geom.MinLineThickness = 0f;

        sprites.Begin(DepthSortMode.Immediate, transformMatrix: ortho);
        ColorRgba ink = new(0, 0, 0, 255);
        ColorRgba white = new(241, 245, 249, 255);
        sprites.DrawOutlinedString(font, "ROD AND FLOAT: EAST, WEST, NORTH, SOUTH; THEN WOOD, IRON, CRYSTAL", new Vector2(12f, 8f), white, ink, 1, 0.9f);
        sprites.DrawOutlinedString(font, "rest", new Vector2(FirstX - 26f, 30f), white, ink, 1, 0.65f);
        for (int col = 0; col < s_columns.Length; col++)
        {
            sprites.DrawOutlinedString(font, s_columns[col].Label, new Vector2(FirstX + ((col + 1) * Column) - 26f, 30f), white, ink, 1, 0.65f);
        }

        sprites.End();
        ScreenshotCapture.Capture(window.Device.Gl, window.Width, window.Height, Path.Combine(outputDir, "fishing.bmp"));
    }

    private static Vector2 FootAt(int col, int row) =>
        new((FirstX + (col * Column)) / Zoom, (FirstY + (row * Row)) / Zoom);

    // Tells the choreography what the server would have, at the times it would have, then draws the last of it.
    private static void Cast(
        GeometryBatch geom,
        VectorArtLibrary art,
        CompiledVectorRig hero,
        CompiledItemVectorArt rod,
        Vector2 foot,
        Direction8 direction,
        FishingPhase phase,
        float age)
    {
        FishingChoreography choreography = new();
        ImpactFeelOptions feel = new();
        // Near enough to stay in its row: below the feet facing south, over the head facing north.
        float reach = direction == Direction8.South ? 16f : direction == Direction8.North ? 46f : 34f;
        Vector2 water = foot + (direction.ToVector() * reach);
        int tx = (int)MathF.Floor(water.X / Tile);
        int ty = (int)MathF.Floor(water.Y / Tile);

        FishingScene At(FishingPhase said, float time)
        {
            FishingView view = new(said, tx, ty, Minnow);
            return choreography.Prepare(in view, foot, Tile, true, feel, time);
        }

        FishingScene scene;
        if (phase == FishingPhase.Waiting)
        {
            _ = At(phase, 10f);
            scene = At(phase, 10f + age);
        }
        else
        {
            _ = At(FishingPhase.Waiting, 8f);
            _ = At(phase, 10f);
            scene = At(phase, 10f + age);
        }

        Vector2 tip = Figure(geom, art, hero, rod, foot, scene.Shows ? scene.Facing : direction, scene.Clip ?? "idle", scene.RodAngle, new HeldTip());
        FishingPresenter.Draw(geom, art, in scene, tip, foot);
    }

    private static Vector2 Figure(
        GeometryBatch geom,
        VectorArtLibrary art,
        CompiledVectorRig hero,
        CompiledItemVectorArt rod,
        Vector2 foot,
        Direction8 direction,
        string clip,
        float? angle,
        HeldTip? tip)
    {
        ActorFeedbackRenderer.DrawContactShadow(geom, foot, 9f);
        VectorRigRenderer.DrawEntityRig(geom, hero, foot, direction, clip, 0.2f, isNormalized: false, equippedItem: rod, art: art, heldTipAngle: angle, heldTip: tip);
        return tip?.Position ?? foot;
    }
}
