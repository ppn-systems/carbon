// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.World.Actors.Mounts;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.OpenGL.States;
using Silk.NET.OpenGL;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>
/// The tameable beasts from <c>--showcase</c>: <c>pets_rest.bmp</c> shows each one standing and sitting from the front,
/// the side and behind, the sitting ones also in solid black, and <c>pets_shake.bmp</c> samples the shake.
/// </summary>
internal sealed class PetSheet : IShowcaseSheet
{
    private const float Zoom = 2f;
    private const float RowHeight = 118f;

    private static readonly (ushort Id, string Name)[] s_species =
        [(101, "slime"), (131, "hound"), (118, "boar"), (103, "wolf"), (123, "moth"), (102, "golem")];

    private const float ArtPixel = 1.5f;

    private static readonly ColorRgba s_backdrop = new(96, 108, 92, 255);
    private static readonly ColorRgba s_paper = new(226, 228, 232, 255);

    public void Draw(SheetSurface surface)
    {
        RenderRest(surface, "pets_rest.bmp");
        RenderShake(surface, "pets_shake.bmp");
        RenderGlad(surface, "pets_glad.bmp");
        surface.Geometry.MinLineThickness = 0f;
    }

    // A row is a species: standing, then sitting, from the front, the side and behind; then the sitting ones in black.
    private static void RenderRest(SheetSurface surface, string file)
    {
        GeometryBatch geom = surface.Geometry;
        VectorArtLibrary art = surface.Art;
        Direction8[] ways = [Direction8.South, Direction8.East, Direction8.North];
        Begin(surface);
        for (int row = 0; row < s_species.Length; row++)
        {
            for (int i = 0; i < ways.Length; i++)
            {
                float x = 70f + (i * 150f);
                Draw(surface, row, new Vector2(x, Foot(row)), ways[i], "idle", 0f);
                Draw(surface, row, new Vector2(x + 75f, Foot(row)), ways[i], Sits(art, row, ways[i]), 0f);
            }
        }

        geom.FillRectangle(new RectangleF(490f / Zoom, 0f, 800f / Zoom, surface.Height / Zoom), s_paper);
        geom.End();
        geom.Begin(Matrix4x4.CreateScale(Zoom, Zoom, 1f) * surface.Screen, new BlendState(BlendingFactor.Zero, BlendingFactor.OneMinusSrcAlpha,
            BlendingFactor.Zero, BlendingFactor.One));
        for (int row = 0; row < s_species.Length; row++)
        {
            for (int i = 0; i < ways.Length; i++)
            {
                Draw(surface, row, new Vector2(560f + (i * 110f), Foot(row)), ways[i], Sits(art, row, ways[i]), 0f);
            }
        }

        geom.End();
        Names(surface);
        surface.Save(file);
    }

    private static void RenderShake(SheetSurface surface, string file)
    {
        GeometryBatch geom = surface.Geometry;
        float[] moments = [0f, 0.125f, 0.25f, 0.375f, 0.5f, 0.625f, 0.75f, 1f];
        Begin(surface);
        for (int row = 0; row < s_species.Length; row++)
        {
            for (int i = 0; i < moments.Length; i++)
            {
                Draw(surface, row, new Vector2(70f + (i * 80f), Foot(row)), Direction8.South, "shake", moments[i], normalized: true);
                Draw(surface, row, new Vector2(720f + (i * 70f), Foot(row)), Direction8.East, "shake", moments[i], normalized: true);
            }
        }

        geom.End();
        Names(surface);
        surface.Save(file);
    }

    // The two hops of a glad pet from the front and from the side; on the right the same in solid black.
    private static void RenderGlad(SheetSurface surface, string file)
    {
        GeometryBatch geom = surface.Geometry;
        float[] moments = [0f, 0.09f, 0.27f, 0.45f, 0.63f, 0.81f];
        Begin(surface);
        for (int row = 0; row < s_species.Length; row++)
        {
            for (int i = 0; i < moments.Length; i++)
            {
                DrawGlad(surface, row, new Vector2(60f + (i * 62f), Foot(row)), Direction8.South, moments[i]);
                DrawGlad(surface, row, new Vector2(440f + (i * 62f), Foot(row)), Direction8.East, moments[i]);
            }
        }

        geom.FillRectangle(new RectangleF(810f / Zoom, 0f, 480f / Zoom, surface.Height / Zoom), s_paper);
        for (int row = 0; row < s_species.Length; row++)
        {
            for (int i = 0; i < moments.Length; i++)
            {
                int body = geom.BeginVeil();
                DrawGlad(surface, row, new Vector2(870f + (i * 72f), Foot(row)), Direction8.East, moments[i]);
                _ = geom.TintBelow(body, float.MinValue, SheetColours.Black, 1f);
            }
        }

        geom.End();
        Names(surface);
        surface.Save(file);
    }

    private static void DrawGlad(SheetSurface surface, int row, Vector2 foot, Direction8 direction, float time)
    {
        if (surface.Art.TryGetMonster(s_species[row].Id, out CompiledVectorRig? rig))
        {
            RigPoseLayers layers = new() { Mood = new PoseGesture(rig.Build!.Gestures.Glad, time) };
            VectorRigRenderer.DrawEntityRig(
                surface.Geometry, rig, foot / Zoom, direction, "idle", 0f, isNormalized: false, art: surface.Art, layers: layers);
        }
    }

    private static float Foot(int row) => (row * RowHeight) + 108f;

    private static void Begin(SheetSurface surface)
    {
        surface.Clear(s_backdrop);
        surface.Geometry.MinLineThickness = 1f / Zoom;
        surface.Geometry.Begin(Matrix4x4.CreateScale(Zoom, Zoom, 1f) * surface.Screen);
    }

    private static void Names(SheetSurface surface)
    {
        surface.Sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
        for (int row = 0; row < s_species.Length; row++)
        {
            surface.Label(s_species[row].Name, new Vector2(8f, (row * RowHeight) + 4f), ColorRgba.White, 0.75f);
        }

        surface.Sprites.End();
    }

    private static string Sits(VectorArtLibrary art, int row, Direction8 way) =>
        art.TryGetMonster(s_species[row].Id, out CompiledVectorRig? rig) ? PetPose.SitsIn(rig, way) : PetPose.Rest;

    // foot is in screen pixels.
    private static void Draw(
        SheetSurface surface, int row, Vector2 foot, Direction8 direction, string clip, float time, bool normalized = false)
    {
        GeometryBatch geom = surface.Geometry;
        VectorArtLibrary art = surface.Art;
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
