// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Common.Worlds;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts;
using Carbon.Desktop.Rendering.PostProcessing;
using Carbon.Desktop.Rendering.World.Props;
using Carbon.Desktop.Rendering.World.Underground;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.Composition.Passes;

/// <summary>Moves on everything that has a clock, before the value of a frame is made.</summary>
internal sealed class FrameClocks
{
    private readonly WorldSky _sky;
    private readonly CombatFeedbackTracker _feedback;
    private readonly ImpactPresenter _impact;
    private readonly PropImpactPresenter _props;
    private readonly LoadedArt _art;
    private readonly WorldPreset _preset;
    private readonly ImpactTargetResolver _targets = new();

    public FrameClocks(
        WorldSky sky, CombatFeedbackTracker feedback, ImpactPresenter impact, PropImpactPresenter props, LoadedArt art, WorldPreset preset)
    {
        _sky = sky;
        _feedback = feedback;
        _impact = impact;
        _props = props;
        _art = art;
        _preset = preset;
        this.Strikes = new StrikeClock(sky.Scene, impact);
        _impact.Targets = _targets;
    }

    /// <summary>Gets the animation time in seconds.</summary>
    public float Time { get; private set; }

    /// <summary>Gets the light the hero carries.</summary>
    public PlayerLightProfile HeroLight { get; private set; }

    /// <summary>Gets the light and air of the land under the hero.</summary>
    public LandAir Air { get; } = new();

    /// <summary>Gets the clock of the lightning.</summary>
    public StrikeClock Strikes { get; }

    private bool Plain => _preset.Quality == GraphicsQuality.Low;

    public void Advance(IWorldReadModel world, ChunkWorld2D chunks, CameraRig2D rig, in FrameStep step, Vector2? aimed, ImpactFeelOptions feel)
    {
        this.Time += step.Dt;
        this.HeroLight = PlayerLightResolver.Resolve(world, world, world.WorldKind == WorldKind.Dungeon);
        _sky.Enter(world.WorldKind);
        Vector2 hero = world.LocalPlayerInterpolatedPosition / chunks.TileSize;
        _sky.Arrival.Advance(UndergroundPlaces.At(chunks.Generator, (int)MathF.Floor(hero.X), (int)MathF.Floor(hero.Y)), step.Dt);
        _sky.Scene.NightVisionActive = this.HeroLight.HasNightVision;
        WaterView water = world.LocalWater;
        _sky.Scene.Depth = DepthLight.For(in water);
        _sky.Advance(
            new ServerSky(
                world.Sky.TimeHour,
                world.Sky.Weather,
                world.Sky.RainIntensity,
                world.Sky.MoonPhase,
                world.Sky.NightEvent,
                world.Sky.NightEventPhase,
                world.Sky.IsNight,
                world.Sky.ServerSeconds),
            step.Dt,
            step.TimeScale);

        _feedback.Update(world, world, world.Events, step.Dt, this.Time, aimed);
        this.Air.Advance(world, chunks, _sky, step.Dt);
        this.UpdateImpact(world, ImpactView(rig, in step), feel, step.Dt);
        _props.Update(world, world, world.Events, world, new PropFrame(step.Dt, this.Time, feel, this.Plain));
        this.Strikes.Advance(world, chunks.TileSize, step.Dt, feel);
        _art.Actors.BeginFrame(step.Dt, this.Time, _sky.Wind, this.Plain);
    }

    /// <summary>Moves the presentation of hits on.</summary>
    internal void UpdateImpact(IWorldReadModel world, RectangleF view, ImpactFeelOptions feel, float dt)
    {
        _targets.Bind(world, world, _art.Library);
        _impact.AlliesAndStains = !this.Plain;
        _impact.ViewBounds = view;
        _impact.Update(world, world.Events, dt, feel, _feedback);
    }

    // The presentation of hits measures the view from its centre and size, not from the edges a frame is culled by.
    private static RectangleF ImpactView(CameraRig2D rig, in FrameStep step)
    {
        float width = step.Width / rig.Camera.Zoom;
        float height = step.Height / rig.Camera.Zoom;
        return new RectangleF(rig.Camera.Position.X - (width * 0.5f), rig.Camera.Position.Y - (height * 0.5f), width, height);
    }
}
