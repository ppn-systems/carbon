// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;
using System.Numerics;
using Silk.NET.OpenGL;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Capture;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.States;
using Carbon.Graphics.Windowing.Abstractions;

namespace Carbon.ScreenshotTool;

/// <summary>
/// The tameable beasts from <c>--showcase</c>: <c>pets_rest.bmp</c> shows each one standing and sitting from the front,
/// the side and behind, the sitting ones also in solid black, and <c>pets_shake.bmp</c> samples the shake.
/// </summary>
internal static class PetSheet
{
    private const float Zoom = 2f;
    private const float RowHeight = 118f;

    private static readonly (ushort Id, string Name)[] s_species =
        [(101, "slime"), (131, "hound"), (118, "boar"), (103, "wolf"), (123, "moth"), (102, "golem")];

    private const float ArtPixel = 1.5f;

    private static readonly ColorRgba s_backdrop = new(96, 108, 92, 255);
    private static readonly ColorRgba s_paper = new(226, 228, 232, 255);

    /// <summary>Renders the two pages into <paramref name="outputDir"/>.</summary>
    public static void Render(
        IGameWindow window, GeometryBatch geom, SpriteBatch sprites, BitmapFont font, VectorArtLibrary art, Matrix4x4 ortho, string outputDir)
    {
        RenderRest(window, geom, sprites, font, art, ortho, Path.Combine(outputDir, "pets_rest.bmp"));
        RenderShake(window, geom, sprites, font, art, ortho, Path.Combine(outputDir, "pets_shake.bmp"));
        geom.MinLineThickness = 0f;
    }

    // A row is a species: standing, then sitting, from the front, the side and behind; then the sitting ones in black.
    private static void RenderRest(IGameWindow window, GeometryBatch geom, SpriteBatch sprites, BitmapFont font, VectorArtLibrary art, Matrix4x4 ortho, string path)
    {
        Direction8[] ways = [Direction8.South, Direction8.East, Direction8.North];
        Begin(window, geom, ortho);
        for (int row = 0; row < s_species.Length; row++)
        {
            for (int i = 0; i < ways.Length; i++)
            {
                float x = 70f + (i * 150f);
                Draw(geom, art, row, new Vector2(x, Foot(row)), ways[i], "idle", 0f);
                Draw(geom, art, row, new Vector2(x + 75f, Foot(row)), ways[i], Sits(art, row, ways[i]), 0f);
            }
        }

        geom.FillRectangle(new RectangleF(490f / Zoom, 0f, 800f / Zoom, window.Height / Zoom), s_paper);
        geom.End();
        geom.Begin(Matrix4x4.CreateScale(Zoom, Zoom, 1f) * ortho, new BlendState(BlendingFactor.Zero, BlendingFactor.OneMinusSrcAlpha, BlendingFactor.Zero, BlendingFactor.One));
        for (int row = 0; row < s_species.Length; row++)
        {
            for (int i = 0; i < ways.Length; i++)
            {
                Draw(geom, art, row, new Vector2(560f + (i * 110f), Foot(row)), ways[i], Sits(art, row, ways[i]), 0f);
            }
        }

        geom.End();
        Names(sprites, font, ortho);
        ScreenshotCapture.Capture(window.Device.Gl, window.Width, window.Height, path);
    }

    private static void RenderShake(IGameWindow window, GeometryBatch geom, SpriteBatch sprites, BitmapFont font, VectorArtLibrary art, Matrix4x4 ortho, string path)
    {
        float[] moments = [0f, 0.125f, 0.25f, 0.375f, 0.5f, 0.625f, 0.75f, 1f];
        Begin(window, geom, ortho);
        for (int row = 0; row < s_species.Length; row++)
        {
            for (int i = 0; i < moments.Length; i++)
            {
                Draw(geom, art, row, new Vector2(70f + (i * 80f), Foot(row)), Direction8.South, "shake", moments[i], normalized: true);
                Draw(geom, art, row, new Vector2(720f + (i * 70f), Foot(row)), Direction8.East, "shake", moments[i], normalized: true);
            }
        }

        geom.End();
        Names(sprites, font, ortho);
        ScreenshotCapture.Capture(window.Device.Gl, window.Width, window.Height, path);
    }

    private static float Foot(int row) => (row * RowHeight) + 108f;

    private static string Sits(VectorArtLibrary art, int row, Direction8 way) =>
        art.TryGetMonster(s_species[row].Id, out CompiledVectorRig? rig) ? PetPose.SitsIn(rig, way) : PetPose.Rest;

    private static void Begin(IGameWindow window, GeometryBatch geom, Matrix4x4 ortho)
    {
        window.Device.SetClearColor(new Vector4(s_backdrop.R / 255f, s_backdrop.G / 255f, s_backdrop.B / 255f, 1f));
        window.Device.Clear(ClearBufferMask.ColorBufferBit);
        geom.MinLineThickness = 1f / Zoom;
        geom.Begin(Matrix4x4.CreateScale(Zoom, Zoom, 1f) * ortho);
    }

    private static void Names(SpriteBatch sprites, BitmapFont font, Matrix4x4 ortho)
    {
        sprites.Begin(DepthSortMode.Immediate, transformMatrix: ortho);
        for (int row = 0; row < s_species.Length; row++)
        {
            sprites.DrawOutlinedString(font, s_species[row].Name, new Vector2(8f, (row * RowHeight) + 4f), ColorRgba.White, ColorRgba.Black, 1, 0.75f);
        }

        sprites.End();
    }

    // foot is in screen pixels.
    private static void Draw(
        GeometryBatch geom, VectorArtLibrary art, int row, Vector2 foot, Direction8 direction, string clip, float time, bool normalized = false)
    {
        if (art.TryGetMonster(s_species[row].Id, out CompiledVectorRig? rig))
        {
            VectorRigRenderer.DrawEntityRig(geom, rig, foot / Zoom, direction, clip, time, normalized, art: art);
            if (clip == PetPose.Shake)
            {
                // The drops as the game draws them, on its art cell.
                float cell = geom.MinLineThickness;
                geom.MinLineThickness = ArtPixel;
                PetDrops.Draw(geom, foot / Zoom, rig.WorldHeight, time * PetPosture.ShakeSeconds, (ulong)row, reduceMotion: false);
                geom.MinLineThickness = cell;
            }
        }
    }
}
