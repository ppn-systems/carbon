// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Rendering.Atmospherics;
using Carbon.App.Rendering.Atmospherics.Particles;
using Carbon.App.Rendering.Atmospherics.Weather;
using Carbon.App.Rendering.Camera;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.App.Rendering.Common.Mines;
using Carbon.App.Rendering.World.Structures.Lighting;
using Carbon.App.Rendering.World.Underground;
using Carbon.App.Rendering.World.Weathering;
using Carbon.Contracts.Common.Worlds;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;

namespace Carbon.App.Rendering.Composition;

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
    private readonly DeepGlows _deep = new();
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
        GeometryBatch batch, IWorldTerrainView terrain, ChunkWorld2D chunkWorld, List<PointLight> lights, in SkyFrame sky, in ViewBounds view,
        in GroundUnder under)
    {
        float tileSize = chunkWorld.TileSize;
        RectangleF seen = view.Rect;
        FireScene scene = new(
            sky.Time, WildPixels.Length(Cell, WildPixels.Of(batch)), sky.Rain, sky.Rich && !sky.ReduceMotion, !sky.Rich || sky.ReduceMotion,
            sky.ReduceFlashes, sky.Gloom > 0.02f, sky.Wind);
        if (terrain.WorldKind == WorldKind.Dungeon)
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
            else if (spot.Place == UndergroundPlace.Deep)
            {
                _deep.Draw(batch, chunkWorld, lights, in seen, sky.Time, sky.ReduceMotion, sky.Rich, scene.CollectLights);
            }

            ArenaFloorEffects.Draw(
                batch, in spot, under.Tower.View.Floor, terrain.LocalPlayerInterpolatedPosition, tileSize, lights, sky.Time,
                sky.ReduceMotion, scene.CollectLights);
            ArenaTorches.Draw(batch, arrival, terrain.LocalPlayerInterpolatedPosition, lights, tileSize, in seen, in scene, sky.ReduceMotion);
            return;
        }

        WaterView water = terrain.LocalWater;
        WildsFrame frame = new(
            sky.Time, sky.Rich, water.SwimState == SwimState.Diving, new Vector2(view.MinX, view.MinY), new Vector2(view.MaxX, view.MaxY),
            terrain.LocalPlayerInterpolatedPosition);
        float moon = sky.NightDepth * SkyLightRule.MoonBrightness(sky.Moon);
        wilds.DrawGround(
            batch, chunkWorld, tileSize, lights, in frame, MoonPools.Intensity(moon, sky.Rain), sky.ReduceFlashes, sky.ReduceMotion);
        if (sky.Rich)
        {
            _splashes.Draw(batch, chunkWorld, in seen, sky.Rain * (1f - sky.SnowShare), sky.Time, under.Puddles);
        }

        _fires.Draw(batch, chunkWorld, lights, in seen, in scene, under.Roofs);
        outposts.Find(chunkWorld, lights, in seen, in scene);
        _lamps.Draw(batch, chunkWorld, terrain.WorldKind, lights, in seen, in scene, sky.Gloom, sky.Rich);
    }
}
