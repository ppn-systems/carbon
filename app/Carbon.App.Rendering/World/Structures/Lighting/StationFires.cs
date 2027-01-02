// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Rendering.Atmospherics;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.App.Rendering.World.Ruins;
using Carbon.Contracts.Maps.Building;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Caverns.Hidden;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Landmarks.Places;
using Carbon.Maps.Streaming;

namespace Carbon.App.Rendering.World.Structures.Lighting;

/// <summary>
/// The fires of the stations in view (campfires, furnaces, torches, cooking pots, fireplaces), the rings of the waystones
/// and the light of every structure that has one. It is drawn on the ground, over the baked station art and under every
/// figure, roof and crown.
/// </summary>
internal sealed class StationFires
{
    // The smoke leaves the pot above its lid and the campfire above its flame, in the units of the 32-unit tile.
    private const float PotSmokeHeight = 8f;

    private readonly VisibleStructureEffectIndex _index = new(StationLights.Kinds);

    /// <summary>
    /// Draws the fires in view and adds the lights that reach it. A fire under a roof lights no further than the roof is
    /// open (<paramref name="roofs"/>).
    /// </summary>
    public void Draw(
        GeometryBatch batch,
        ChunkWorld2D chunkWorld,
        List<PointLight> lights,
        in RectangleF view,
        in FireScene scene,
        IRoofOpacity? roofs = null)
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
                // The cache of a closed chamber gives itself away by no light (ADR-228 D11).
                if (HiddenChambers.Hides(chunkWorld, tx, ty))
                {
                    continue;
                }

                // A piece of many tiles shines and moves once, from its anchor.
                if (kind is StructureKind.HotSpring or StructureKind.EmberBowl && !IsAnchor(chunkWorld, tx, ty))
                {
                    continue;
                }

                Vector2 corner = new(tx * tileSize, ty * tileSize);
                float seed = AmbientAnimator.Hash01(1847u, (tx * 7919) + ty);
                if (scene.CollectLights)
                {
                    float open = roofs is null ? 1f : 1f - roofs.OfTile(tx, ty);
                    if (kind is StructureKind.EmberBowl or StructureKind.GatePillar)
                    {
                        open *= RuinBreath.Of(scene.Time, seed, scene.Still || scene.SteadyLight);
                    }

                    StationLights.Shine(lights, in light, corner + (light.Offset * scale), scene.Time, seed, scene.SteadyLight, in view, open);
                }

                if (InView(corner, tileSize, kind == StructureKind.HotSpring ? SpringPool.Width : 1, in view))
                {
                    DrawFire(batch, chunkWorld, kind, tx, ty, corner, scale, seed, in scene);
                }
            }
        }
    }

    // A station can draw a little over its own tile: the smoke above it and the ring around it.
    private static bool InView(Vector2 corner, float tileSize, int tiles, in RectangleF view) =>
        corner.X + (tileSize * (tiles + 1)) >= view.X && corner.X - tileSize <= view.X + view.Width &&
        corner.Y + (tileSize * (tiles + 1)) >= view.Y && corner.Y - tileSize <= view.Y + view.Height;

    private static bool IsAnchor(ChunkWorld2D chunkWorld, int tx, int ty) =>
        chunkWorld.Records.TryGetRecord(tx, ty, out StructureRecord record) && record.AnchorOffsetX == 0 && record.AnchorOffsetY == 0;

    private static void DrawFire(
        GeometryBatch batch, ChunkWorld2D chunkWorld, StructureKind kind, int tx, int ty, Vector2 corner, float scale, float seed,
        in FireScene scene)
    {
        // A fire under a roof has no wind: neither its flame nor its smoke leans.
        bool roofed = chunkWorld.Buildings.Roofs.IsRoofedAt(tx, ty);
        WindField wind = roofed ? scene.Wind.Sheltered : scene.Wind;

        // Each foot is the lower edge of the flame painted in the station's art, so the pixel flame covers it.
        if (kind == StructureKind.Campfire)
        {
            DrawFlame(batch, chunkWorld, FlameShape.Campfire, corner + (new Vector2(16f, 22f) * scale), tx, ty, seed, in scene);
            if (scene.Rich)
            {
                PixelFlame.DrawPlume(batch, corner + (new Vector2(16f, 22f) * scale), scene.Cell, scene.Time, seed, in wind);
            }
        }
        else if (kind is StructureKind.StandingTorch or StructureKind.WallTorch)
        {
            // A wall torch turned to a side wall holds its flame to that side, as its art does.
            StructureRotation turned = chunkWorld.Records.TryGetRecord(tx, ty, out StructureRecord record) ? record.Rotation : StructureRotation.North;
            float footX = turned == StructureRotation.West ? 7f : turned == StructureRotation.East ? 25f : 16f;
            DrawFlame(batch, chunkWorld, FlameShape.Torch, corner + (new Vector2(footX, 10f) * scale), tx, ty, seed, in scene);
        }
        else if (kind is StructureKind.CookingPot or StructureKind.Furnace or StructureKind.Fireplace)
        {
            DrawFlame(batch, chunkWorld, FlameShape.Hearth, corner + (new Vector2(16f, 28f) * scale), tx, ty, seed, in scene);
            if (scene.Rich && kind == StructureKind.CookingPot)
            {
                PixelFlame.DrawSmoke(batch, corner + (new Vector2(16f, PotSmokeHeight) * scale), scene.Cell, scene.Time, seed, in wind);
            }
        }
        else if (kind == StructureKind.Waystone)
        {
            WaystoneEffectRenderer.DrawRing(batch, corner + (new Vector2(16f, 8f) * scale), scene.Cell, scene.Time, seed, scene.Still);
        }

        else if (kind == StructureKind.HotSpring)
        {
            SpringPainter.DrawWater(batch, corner, scale, scene.Cell, scene.Time, seed, !scene.Rich);
            if (scene.Rich && !scene.Still)
            {
                SpringPainter.DrawVeil(batch, corner, scale, scene.Time, seed, scene.Wind);
            }
        }

        // Any other kind is a lamp: its picture is its art, it only shines.
    }

    private static void DrawFlame(
        GeometryBatch batch, ChunkWorld2D chunkWorld, FlameShape shape, Vector2 foot, int tx, int ty, float seed, in FireScene scene)
    {
        int picture = PixelFlame.PictureAt(scene.Time, seed, scene.Still);
        bool roofed = chunkWorld.Buildings.Roofs.IsRoofedAt(tx, ty);
        bool lean = !scene.Still && !roofed && scene.Wind.Gust(foot) > 0.5f;
        bool low = scene.Rain > 0.05f && !roofed;
        PixelFlame.Draw(batch, shape, foot, scene.Cell, picture, lean, low);
    }
}
