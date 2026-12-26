// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.World;
using Carbon.Desktop.Rendering.World.Structures;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;
using Carbon.Desktop.Rendering.World.Weathering;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>
/// What lies and burns on the ground in view: the splashes of the rain, the fires and lanterns and the wild things.
/// Nothing lives in caves, and no rain falls there.
/// </summary>
/// <param name="wilds">The wild things, which this finds the places of.</param>
internal sealed class GroundSky(Wilds wilds)
{
    private const float Cell = 1.5f;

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
            sky.ReduceFlashes, sky.Gloom > 0.02f);
        RiftView rift = world.Rift.View;
        if (world.WorldKind == WorldKind.Dungeon)
        {
            wilds.Clear();
            _lamps.Glass.Clear(); // the lanterns of the last world are not hung here
            _fires.Draw(batch, chunkWorld, lights, in seen, in scene);
            RiftTorchRenderer.Draw(batch, in rift, world.LocalPlayerInterpolatedPosition, lights, tileSize, in seen, in scene);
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
        _lamps.Draw(batch, chunkWorld, world.WorldKind, lights, in seen, in scene, sky.Gloom, sky.Rich);
        RiftTorchRenderer.Draw(batch, in rift, world.LocalPlayerInterpolatedPosition, lights, tileSize, in seen, in scene);
    }
}
