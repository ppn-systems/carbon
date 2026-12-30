// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.World.Underground.Motherlode;
using Carbon.Desktop.Rendering.World.Weathering.Trails;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Underground;

/// <summary>
/// What moves or shines in a cave over the baked ground: the faint glow of a landmark, the water of a fall, the seam of a
/// motherlode and the still puddles that give back the nearest light.
/// </summary>
internal sealed class CaveEffects
{
    private const float Cell = 1.5f;
    private const float FallSeconds = 0.55f;
    private const float GleamSpan = 170f;

    private static readonly ColorRgba s_water = new(0x22, 0x38, 0x52, 0xC8);
    private static readonly ColorRgba s_edge = new(0x5A, 0x7E, 0xA4, 0xA0);
    private static readonly ColorRgba s_drop = new(0xE4, 0xF4, 0xFF, 0xD0);
    private static readonly ColorRgba s_crystal = new(0x6E, 0x9C, 0xFF);
    private static readonly ColorRgba s_caps = new(0x4F, 0xE0, 0xC0);
    private static readonly ColorRgba s_fall = new(0x8C, 0xC4, 0xF0);

    /// <summary>The most landmarks lit at once: with the foot lights and a crypt's chest, two dozen added lights.</summary>
    public const int MostLights = 8;

    private const float LightSpan = 112f;

    private readonly CaveSceneCache _scenes = new();
    private readonly PuddleShape _shape = new();

    /// <summary>Draws the effects of the caves in view.</summary>
    public void Draw(
        GeometryBatch batch, ChunkWorld2D world, List<PointLight> lights, in RectangleF view, float time, bool reduceMotion,
        bool puddles, bool collectLights)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(lights);
        float tileSize = world.TileSize;
        this.Landmarks(batch, world, lights, in view, tileSize, time, reduceMotion, collectLights);
        MotherlodeSeam.Draw(batch, world, lights, in view, time, reduceMotion, collectLights);
        if (puddles)
        {
            this.Puddles(batch, world, lights, in view, tileSize);
        }
    }

    private void Landmarks(
        GeometryBatch batch, ChunkWorld2D world, List<PointLight> lights, in RectangleF view, float tileSize, float time,
        bool reduceMotion, bool collectLights)
    {
        float square = CaveLandmarks.Square * tileSize;
        int lit = 0;
        for (int sy = Square(view.Y - 64f, square); sy <= Square(view.Y + view.Height + 64f, square); sy++)
        {
            for (int sx = Square(view.X - 128f, square); sx <= Square(view.X + view.Width + 128f, square); sx++)
            {
                if (!_scenes.TryGetLandmark(world, sx, sy, out CaveLandmark landmark) ||
                    landmark.Kind == CaveLandmarkKind.GiantRibs)
                {
                    continue;
                }

                float scale = tileSize / 32f;
                Vector2 corner = new(landmark.TileX * tileSize, ((landmark.TileY + 1) * tileSize) - (40f * scale));
                Vector2 middle = corner + new Vector2(64f * scale, 24f * scale);
                if (collectLights && lit < MostLights && Reaches(in view, middle))
                {
                    lit++;
                    ColorRgba glow = landmark.Kind == CaveLandmarkKind.CrystalVein ? s_crystal
                        : landmark.Kind == CaveLandmarkKind.GlowRoots ? s_caps
                        : s_fall;
                    lights.Add(new PointLight(middle + new Vector2(0f, 8f), LightSpan, glow, 0.8f, Coreless: true, Unnaming: true));
                }

                if (landmark.Kind == CaveLandmarkKind.ThinFall)
                {
                    Water(batch, corner, scale, reduceMotion ? 0f : time);
                }
            }
        }
    }

    private static bool Reaches(in RectangleF view, Vector2 at) =>
        at.X > view.X - LightSpan && at.X < view.X + view.Width + LightSpan &&
        at.Y > view.Y - LightSpan && at.Y < view.Y + view.Height + LightSpan;

    // Bright drops run down the threads of the fall, and the foam at its foot stirs.
    private static void Water(GeometryBatch batch, Vector2 corner, float scale, float time)
    {
        for (int thread = 0; thread < ThinFallShape.Threads; thread++)
        {
            for (int i = 0; i < 3; i++)
            {
                float age = ((time / FallSeconds) + (i / 3f) + (thread * 0.21f)) % 1f;
                int row = (int)(age * age * (ThinFallShape.Foot - 2));
                (int left, int width) = ThinFallShape.Span(thread, row);
                batch.FillRectangle(
                    new RectangleF(corner.X + ((left + (width / 2)) * Cell * scale), corner.Y + (row * Cell * scale), Cell, Cell * 2f),
                    s_drop);
            }
        }

        ReadOnlySpan<(int X, int Y)> foam = [(32, 22), (40, 19), (47, 20), (54, 22)];
        for (int i = 0; i < foam.Length; i++)
        {
            float x = foam[i].X + MathF.Round(MathF.Sin((time * 5f) + (i * 1.7f)) * 1.5f);
            batch.FillRectangle(new RectangleF(corner.X + (x * Cell * scale), corner.Y + (foam[i].Y * Cell * scale), Cell * 2f, Cell), s_drop);
        }
    }

    private void Puddles(GeometryBatch batch, ChunkWorld2D world, List<PointLight> lights, in RectangleF view, float tileSize)
    {
        float square = CavePuddles.Square * tileSize;
        for (int sy = Square(view.Y - 96f, square); sy <= Square(view.Y + view.Height, square); sy++)
        {
            for (int sx = Square(view.X - 96f, square); sx <= Square(view.X + view.Width, square); sx++)
            {
                if (_scenes.TryGetPuddle(world, sx, sy, out PuddleSpot spot))
                {
                    this.Puddle(batch, in spot, lights);
                }
            }
        }
    }

    private void Puddle(GeometryBatch batch, in PuddleSpot spot, List<PointLight> lights)
    {
        _shape.Fill(in spot, 1f);
        for (int row = 0; row < _shape.Rows; row++)
        {
            ulong bits = _shape.Row(row);
            ulong above = _shape.Row(row - 1);
            while (PuddleShape.TryTakeRun(ref bits, out int from, out int to))
            {
                float y = spot.Corner.Y + (row * PuddleSpot.Cell);
                batch.FillRectangle(
                    new RectangleF(spot.Corner.X + (from * PuddleSpot.Cell), y, (to - from) * PuddleSpot.Cell, PuddleSpot.Cell),
                    above == 0UL ? s_edge : s_water);
            }
        }

        this.Gleam(batch, in spot, lights);
    }

    // The nearest light lies in the water as a short broken streak in its colour.
    private void Gleam(GeometryBatch batch, in PuddleSpot spot, List<PointLight> lights)
    {
        Vector2 middle = spot.Middle;
        float nearest = GleamSpan * GleamSpan;
        ColorRgba color = s_edge;
        float lean = 0f;
        for (int i = 0; i < lights.Count; i++)
        {
            float distance = Vector2.DistanceSquared(lights[i].Position, middle);
            if (distance < nearest)
            {
                nearest = distance;
                color = lights[i].Color;
                lean = Math.Clamp((lights[i].Position.X - middle.X) / GleamSpan, -1f, 1f);
            }
        }

        Vector2 at = WildPixels.Snap(middle + new Vector2(lean * spot.Columns * 0.4f, -4.5f), PuddleSpot.Cell);
        batch.FillRectangle(new RectangleF(at.X - 4.5f, at.Y, 9f, PuddleSpot.Cell), color with { A = 0xE0 });
        batch.FillRectangle(new RectangleF(at.X - 3f, at.Y + 3f, 6f, PuddleSpot.Cell), color with { A = 0xA0 });
        batch.FillRectangle(new RectangleF(at.X - 1.5f, at.Y + 6f, 3f, PuddleSpot.Cell), color with { A = 0x70 });
    }

    private static int Square(float at, float side) => (int)MathF.Floor(at / side);
}
