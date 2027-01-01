// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Rendering.Atmospherics;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.App.Rendering.World.Actors.Badges;
using Carbon.App.Rendering.World.Frame;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.App.Rendering.Composition.Passes;

/// <summary>The lights of the deep, and the weather over the view.</summary>
internal sealed class WeatherPass(LoadedArt art, WorldSky sky)
{
    private readonly DiverLights _divers = new();

    public void Draw(in WorldFrame frame, GeometryBatch batch, List<PointLight> lights, in FigureViews views)
    {
        WaterView water = views.Terrain.LocalWater;
        RectangleF view = frame.View.Rect;
        bool lit = sky.Scene.Gloom > 0.02f;
        _divers.Collect(lights, in water, frame.Hero, in views, in view, frame.Dt, lit, frame.Plain);
        if (lit)
        {
            CreatureLights.Collect(
                lights, art.Library, views.Terrain.RemoteEntities, in view, frame.Time, frame.Feel.ReduceFlashes || frame.Plain, frame.IsNight, views.Terrain.ChunkWorld);
        }

        // The weather joins the scene batch, before the lighting: it is lit like the rest of the world, and it needs no
        // overlay batch (one draw call) of its own.
        if (views.Terrain.WorldKind != Contracts.Common.Worlds.WorldKind.Dungeon && frame.Camera.InteriorBlend < 0.5f)
        {
            SkyFrame skyFrame = frame.Sky;
            bool birds = AmbientLife.Flocks(sky.Overhead.Birds, views.Terrain.WorldKind, water.SwimState) is not null;
            sky.Overhead.Draw(batch, in skyFrame, frame.View, birds);
        }
    }
}
