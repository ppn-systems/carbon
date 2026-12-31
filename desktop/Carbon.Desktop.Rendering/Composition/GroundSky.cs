// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Common.Worlds;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Atmospherics.Particles;
using Carbon.Desktop.Rendering.Atmospherics.Weather;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.Common.Mines;
using Carbon.Desktop.Rendering.World.Structures.Lighting;
using Carbon.Desktop.Rendering.World.Terrain.Roofs.Geometry;
using Carbon.Desktop.Rendering.World.Underground;
using Carbon.Desktop.Rendering.World.Weathering;
using Carbon.Desktop.Rendering.World.Weathering.Trails;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.Composition;

/// <summary>
/// What lies and burns on the ground in view: the splashes of the rain, the fires and lanterns and the wild things.
/// Nothing lives in caves, and no rain falls there.
/// </summary>
/// <param name="wilds">The wild things, which this finds the places of.</param>
/// <param name="arrival">Where under the ground the hero stands and since when.</param>
/// <param name="outposts">The held places it finds, for the overhead pass to draw over.</param>
internal sealed class GroundSky(Wilds wilds, UndergroundArrival arrival, OutpostAmbience outposts)
{
    private const float Cell = 1.5f;

    private readonly CaveEffects _caves = new();
    private readonly StationFires _fires = new();
    private readonly PillarLampRenderer _lamps = new();
    private readonly RainSplashes _splashes = new();

    /// <summary>Gets what draws the glass of the lanterns again over the light map.</summary>
    internal LanternGlassPainter LanternGlass => _lamps.Glass;

    /// <summary>
    /// Draws the ground's part and finds where everything else in the wilds lives this frame (call after the ground, before
    /// anything stands on it).
    /// </summary>
    public void Draw(
        GeometryBatch batch, IWorldReadModel world, ChunkWorld2D chunkWorld, List<PointLight> lights, in SkyFrame sky, in ViewBounds view,
        RoofOpacity? roofs = null, PuddleLayer? puddles = null)
    {
        float tileSize = chunkWorld.TileSize;
        RectangleF seen = view.Rect;
        FireScene scene = new(
            sky.Time, WildPixels.Length(Cell, WildPixels.Of(batch)), sky.Rain, sky.Rich && !sky.ReduceMotion, !sky.Rich || sky.ReduceMotion,
            sky.ReduceFlashes, sky.Gloom > 0.02f, sky.Wind);
        if (world.WorldKind == WorldKind.Dungeon)
        {
            wilds.Clear();
            _lamps.Glass.Clear(); // the lanterns of the last world are not hung here
            _fires.Draw(batch, chunkWorld, lights, in seen, in scene);
            UndergroundSpot spot = arrival.Spot;
            if (spot.Place is UndergroundPlace.Cave or UndergroundPlace.Crypt)
            {
                _caves.Draw(
                    batch, chunkWorld, lights, in seen, sky.Time, sky.ReduceMotion, sky.Rich, scene.CollectLights);
            }

            ArenaFloorEffects.Draw(
                batch, in spot, world.Tower.View.Floor, world.LocalPlayerInterpolatedPosition, tileSize, lights, sky.Time,
                sky.ReduceMotion, scene.CollectLights);
            ArenaTorches.Draw(batch, arrival, world.LocalPlayerInterpolatedPosition, lights, tileSize, in seen, in scene, sky.ReduceMotion);
            return;
        }

        WaterView water = world.LocalWater;
        WildsFrame frame = new(
            sky.Time, sky.Rich, water.SwimState == SwimState.Diving, new Vector2(view.MinX, view.MinY), new Vector2(view.MaxX, view.MaxY),
            world.LocalPlayerInterpolatedPosition);
        float moon = sky.NightDepth * SkyLightRule.MoonBrightness(sky.Moon);
        wilds.DrawGround(
            batch, chunkWorld, tileSize, lights, in frame, MoonPools.Intensity(moon, sky.Rain), sky.ReduceFlashes, sky.ReduceMotion);
        if (sky.Rich)
        {
            _splashes.Draw(batch, chunkWorld, in seen, sky.Rain * (1f - sky.SnowShare), sky.Time, puddles);
        }

        _fires.Draw(batch, chunkWorld, lights, in seen, in scene, roofs);
        outposts.Find(chunkWorld, lights, in seen, in scene);
        _lamps.Draw(batch, chunkWorld, world.WorldKind, lights, in seen, in scene, sky.Gloom, sky.Rich);
    }
}
