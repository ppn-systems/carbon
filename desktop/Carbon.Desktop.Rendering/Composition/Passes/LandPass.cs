// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Atmospherics.Biomes;
using Carbon.Desktop.Rendering.Atmospherics.Particles;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts;
using Carbon.Desktop.Rendering.Water;
using Carbon.Desktop.Rendering.World;
using Carbon.Desktop.Rendering.World.Frame;
using Carbon.Desktop.Rendering.World.SeaPlaces;
using Carbon.Desktop.Rendering.World.Sky;
using Carbon.Desktop.Rendering.World.Terrain;
using Carbon.Desktop.Rendering.World.Terrain.Baking;
using Carbon.Desktop.Rendering.World.Weathering;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Data;

namespace Carbon.Desktop.Rendering.Composition.Passes;

/// <summary>
/// Draws the land under everything that stands: the sky below a town, water, foam, falls, the shades of the sky, haze,
/// what lies on the ground, stains and fields.
/// </summary>
internal sealed class LandPass(WorldSky sky, TownSky town, ImpactPresenter impact, BoundWorld bound, WeatherMarks marks, SeaPlaceRenderer sea)
{
    public void Draw(in WorldFrame frame, GeometryBatch batch, List<PointLight> lights, ChunkMeshStore meshes, IWorldTerrainView terrain, ITowerSession tower)
    {
        bool dungeon = terrain.WorldKind == Contracts.Common.Worlds.WorldKind.Dungeon;
        SkyFrame skyFrame = frame.Sky;
        WaterView water = terrain.LocalWater;
        this.DrawSkyBelow(in frame, batch, terrain);

        // Under the foam and the waterfalls, which lie on the water.
        WaterBody.Draw(batch, in water, frame.Light.NightDepth, sky.Scene.NightVisionActive, frame.Chunks, frame.View.Rect);
        sea.DrawBed(in frame, batch, terrain, lights, sky.Scene.NightVisionActive);
        this.DrawOnTheWater(in frame, batch, in water, dungeon);
        DrawFoamAndFalls(in frame, batch, meshes, terrain);
        sea.DrawBubbles(in frame, batch, terrain);
        if (!dungeon)
        {
            marks.DrawGround(in frame, batch, AmbientAnimator.SkyTint(sky.Clock.Hour, frame.Light.BloodMoon));
            SkyShadows.Draw(batch, AmbientLife.Flocks(sky.Overhead.Birds, terrain.WorldKind, water.SwimState), in skyFrame, frame.TileSize, frame.View);
        }

        // Haze and stains lie on the ground: everything that stands, drops or warns is drawn over them. The haze goes
        // under the flames, which have to reach the composite pass in their own colours.
        if (!frame.Plain)
        {
            BiomeHaze.Draw(
                batch, frame.Time, new Vector2(frame.View.MinX, frame.View.MinY), new Vector2(frame.View.MaxX, frame.View.MaxY),
                frame.Mood.HazeColor, frame.Mood.HazeDensity);
        }

        sky.Ground.Draw(batch, terrain, frame.Chunks, lights, in skyFrame, frame.View, new GroundUnder(tower, bound.Houses?.Opacity, marks.Puddles));
        if (!dungeon)
        {
            marks.DrawGleams(in frame, batch, lights);
        }

        impact.Stains.Draw(batch);
        FarmPlotRenderer.Draw(batch, terrain, frame.Chunks, frame.View, frame.Time, frame.Wind);
        if (frame.ShowSolids)
        {
            DrawSolids(in frame, batch);
        }
    }

    private void DrawSkyBelow(in WorldFrame frame, GeometryBatch batch, IWorldTerrainView terrain)
    {
        if (terrain.WorldKind != Contracts.Common.Worlds.WorldKind.TownHub)
        {
            return;
        }

        town.DrawBelow(batch, frame.Chunks, new SkyView(
            frame.View.Rect, frame.Camera.Camera.Position, frame.Time, sky.Clock.Hour, frame.Sky.Night, frame.Sky.Rain,
            frame.TileSize, frame.ArtPixel > 0f ? frame.ArtPixel : SkyView.DefaultCell, frame.Plain, frame.Feel.ReduceMotion)
        {
            // The island is shaped for the zoom the camera rests at, not the one it is easing through.
            Unit = frame.PixelScale > 1 ? PixelArtPolicy.MinLineWorldWidth(frame.PixelScale, CameraRig2D.RestingZoom) : SkyView.DefaultCell,
        });
    }

    private void DrawOnTheWater(in WorldFrame frame, GeometryBatch batch, in WaterView water, bool dungeon)
    {
        WaterFeel feel = new(frame.Feel.ReduceMotion, frame.Feel.ReduceFlashes, frame.Plain);
        RectangleF seen = frame.View.Rect;
        SeaBedPainter.Draw(batch, in water, frame.Chunks, in seen, frame.Time, feel);
        ColorRgba tint = AmbientAnimator.SkyTint(sky.Clock.Hour, frame.Light.BloodMoon);
        SurfaceLightPainter.Glints(batch, in water, frame.Chunks, in seen, tint, frame.Time, feel);
        if (!dungeon)
        {
            float moon = MoonPools.Moonlight(frame.Light.NightDepth * SkyLightRule.MoonBrightness(frame.Sky.Moon), frame.Sky.Rain);
            SurfaceLightPainter.Moon(batch, in water, frame.Chunks, in seen, frame.Hero, moon, frame.Time, feel);
        }
    }

    private static void DrawFoamAndFalls(in WorldFrame frame, GeometryBatch batch, ChunkMeshStore meshes, IWorldTerrainView terrain)
    {
        foreach (Chunk2D chunk in frame.Chunks.Chunks.Active)
        {
            if (!frame.View.Shows(chunk, frame.TileSize))
            {
                continue;
            }

            MovingWater.DrawShoreFoam(
                batch, meshes.GetShoreSpots(chunk.Key), frame.Time, frame.TileSize, frame.Plain || frame.Feel.ReduceMotion, frame.View);
            // A town in the sky draws its own falls.
            if (terrain.WorldKind != Contracts.Common.Worlds.WorldKind.TownHub)
            {
                MovingWater.DrawWaterfalls(batch, meshes.GetWaterfalls(chunk.Key), frame.Time, frame.View);
            }
        }
    }

    private static void DrawSolids(in WorldFrame frame, GeometryBatch batch)
    {
        float tileSize = frame.TileSize;
        foreach (Chunk2D chunk in frame.Chunks.Chunks.Active)
        {
            if (!frame.View.Shows(chunk, tileSize))
            {
                continue;
            }

            chunk.GetBounds(tileSize, out float left, out float top, out _, out _);
            for (int ly = 0; ly < Chunk2D.Size; ly++)
            {
                for (int lx = 0; lx < Chunk2D.Size; lx++)
                {
                    if (chunk.GetTile(lx, ly).IsSolid)
                    {
                        batch.FillRectangle(
                            new RectangleF(left + (lx * tileSize) + 2f, top + (ly * tileSize) + 2f, tileSize - 4f, tileSize - 4f),
                            new ColorRgba(0, 0, 0, 70));
                    }
                }
            }
        }
    }
}
