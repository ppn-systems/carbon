// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Structures;

/// <summary>
/// The fires of the stations in view (campfires, furnaces, torches, cooking pots, fireplaces), the rings of the waystones
/// and the light of every structure that has one. It is drawn on the ground, over the baked station art and under every
/// figure, roof and crown.
/// </summary>
internal sealed class StationFires
{
    // The smoke leaves the pot above its lid and the campfire above its flame, in the units of the 32-unit tile.
    private const float PotSmokeHeight = 8f;

    // In cells of the flame: smoke leaves its tip, and embers rise from just below it.
    private const float CampfireSmokeCells = 15f;
    private const float EmberCells = 12f;

    private readonly VisibleStructureEffectIndex _index = new(StationLights.Kinds);

    /// <summary>Draws the fires in view and adds the lights that reach it.</summary>
    public void Draw(
        GeometryBatch batch,
        ChunkWorld2D chunkWorld,
        List<PointLight> lights,
        in RectangleF view,
        in FireScene scene)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(chunkWorld);
        _ = _index.Refresh(chunkWorld);
        float tileSize = chunkWorld.TileSize;
        float scale = tileSize / 32f;
        foreach (StructureKind kind in StationLights.Kinds)
        {
            ReadOnlySpan<(int Tx, int Ty)> tiles = _index.GetSpan(kind);
            if (tiles.IsEmpty || !StationLights.TryGet(kind, out StationLight light))
            {
                continue;
            }

            foreach ((int tx, int ty) in tiles)
            {
                Vector2 corner = new(tx * tileSize, ty * tileSize);
                float seed = AmbientAnimator.Hash01(1847u, (tx * 7919) + ty);
                if (scene.CollectLights)
                {
                    StationLights.Shine(lights, in light, corner + (light.Offset * scale), scene.Time, seed, scene.SteadyLight, in view);
                }

                if (InView(corner, tileSize, in view))
                {
                    DrawFire(batch, chunkWorld, kind, tx, ty, corner, scale, seed, in scene);
                }
            }
        }
    }

    // A station can draw a little over its own tile: the smoke above it and the ring around it.
    private static bool InView(Vector2 corner, float tileSize, in RectangleF view) =>
        corner.X + (tileSize * 2f) >= view.X && corner.X - tileSize <= view.X + view.Width &&
        corner.Y + (tileSize * 2f) >= view.Y && corner.Y - tileSize <= view.Y + view.Height;

    private static void DrawFire(
        GeometryBatch batch, ChunkWorld2D chunkWorld, StructureKind kind, int tx, int ty, Vector2 corner, float scale, float seed,
        in FireScene scene)
    {
        // Each foot is the lower edge of the flame painted in the station's art, so the pixel flame covers it.
        if (kind == StructureKind.Campfire)
        {
            DrawFlame(batch, chunkWorld, FlameShape.Campfire, corner + (new Vector2(16f, 22f) * scale), tx, ty, seed, in scene);
            if (scene.Rich)
            {
                PixelFlame.DrawSmoke(batch, corner + (new Vector2(16f, 22f) * scale) - new Vector2(0f, scene.Cell * CampfireSmokeCells), scene.Cell, scene.Time, seed);
                PixelFlame.DrawEmbers(batch, corner + (new Vector2(16f, 22f) * scale) - new Vector2(0f, scene.Cell * EmberCells), scene.Cell, scene.Time, seed);
            }
        }
        else if (kind is StructureKind.StandingTorch or StructureKind.WallTorch)
        {
            DrawFlame(batch, chunkWorld, FlameShape.Torch, corner + (new Vector2(16f, 10f) * scale), tx, ty, seed, in scene);
        }
        else if (kind is StructureKind.CookingPot or StructureKind.Furnace or StructureKind.Fireplace)
        {
            DrawFlame(batch, chunkWorld, FlameShape.Hearth, corner + (new Vector2(16f, 28f) * scale), tx, ty, seed, in scene);
            if (scene.Rich && kind == StructureKind.CookingPot)
            {
                PixelFlame.DrawSmoke(batch, corner + (new Vector2(16f, PotSmokeHeight) * scale), scene.Cell, scene.Time, seed);
            }
        }
        else if (kind == StructureKind.Waystone)
        {
            WaystoneEffectRenderer.DrawRing(batch, corner + (new Vector2(16f, 8f) * scale), scene.Cell, scene.Time, seed, scene.Still);
        }

        // Any other kind is a lamp: its picture is its art, it only shines.
    }

    private static void DrawFlame(
        GeometryBatch batch, ChunkWorld2D chunkWorld, FlameShape shape, Vector2 foot, int tx, int ty, float seed, in FireScene scene)
    {
        int picture = PixelFlame.PictureAt(scene.Time, seed, scene.Still);
        bool lean = !scene.Still && WindField.Gust(scene.Time, foot) > 0.5f;
        bool low = scene.Rain > 0.05f && !chunkWorld.Buildings.IsRoofedAt(tx, ty);
        PixelFlame.Draw(batch, shape, foot, scene.Cell, picture, lean, low);
    }
}
