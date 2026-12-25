// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Desktop.Rendering.Feedback;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>
/// The parts of the sky of one world view and the order they move in: the clock, the thunderstorm, the rain and then the
/// light. A pass takes the part it asks.
/// </summary>
internal sealed class WorldSky
{
    private WorldKind _kind = WorldKind.Overworld;

    /// <summary>Initializes a new instance of the <see cref="WorldSky"/> class.</summary>
    /// <param name="startHour">Hour of day at start (0..24).</param>
    /// <param name="dayLengthSeconds">Real seconds per in-game day.</param>
    /// <param name="forcedRain">Force rain on (true) or off (false), or follow the server's weather (null).</param>
    public WorldSky(float startHour, float dayLengthSeconds, bool? forcedRain)
    {
        this.Clock = new DayClock(startHour, dayLengthSeconds);
        this.Report = new SkyReport(forcedRain);
        this.Ground = new GroundSky(this.Wilds);
        this.Overhead = new OverheadSky(this.Wilds);
    }

    /// <summary>Gets the clock of the day.</summary>
    public DayClock Clock { get; }

    /// <summary>Gets what the server said last.</summary>
    public SkyReport Report { get; }

    /// <summary>Gets the thunderstorm.</summary>
    public Thunderstorm Storm { get; } = new();

    /// <summary>Gets the sky as the scene reads it.</summary>
    public SceneSky Scene { get; } = new();

    /// <summary>Gets what falls: rain or snow by the biome.</summary>
    public Precipitation Precipitation { get; } = new();

    /// <summary>Gets the wild things.</summary>
    public Wilds Wilds { get; } = new();

    /// <summary>Gets what lies on the ground.</summary>
    public GroundSky Ground { get; }

    /// <summary>Gets what flies and falls overhead.</summary>
    public OverheadSky Overhead { get; }

    /// <summary>Gets or sets the player's settings the sky answers to.</summary>
    public ImpactFeelOptions Feel { get; set; } = ImpactFeelOptions.Default;

    /// <summary>Sets the kind of world; another one takes its light over at once.</summary>
    public void Enter(WorldKind kind)
    {
        if (_kind != kind)
        {
            _kind = kind;
            this.Scene.Forget();
        }
    }

    /// <summary>
    /// One frame of the sky. Offline the local day runs at <paramref name="timeScale"/>. Online the server owns the hour and
    /// the weather, and only the animations and the easing run, on real frame time.
    /// </summary>
    public void Advance(in ServerSky said, float frameDt, float timeScale)
    {
        this.Report.Hear(in said);
        if (said.Hour is float hour)
        {
            this.Clock.SyncTo(hour);
            this.Update(0f);
            this.Animate(frameDt);
        }
        else
        {
            this.Update(frameDt * timeScale);
        }
    }

    /// <summary>Advances the day, asks the rule for the light and eases toward it.</summary>
    public void Update(float dt)
    {
        this.Stir(dt);
        this.Clock.PassDay(dt);
        if (_kind == WorldKind.Dungeon)
        {
            this.Storm.Quench();
        }

        ImpactFeelOptions feel = this.Feel;
        this.Scene.Want(SkyLightRule.For(new SkyConditions(
            _kind,
            this.Clock.Hour,
            this.Report.Moon,
            this.Report.NightEvent,
            this.Report.NightEventPhase,
            this.Report.Rain,
            this.Report.Weather == Contracts.Maps.WeatherKind.Thunder,
            this.Storm.ShownFlash(in feel),
            this.Scene.NightVisionActive)));
        this.Scene.Ease(dt, this.Storm.Flash);
    }

    /// <summary>Advances the animations and the easing without moving the hour.</summary>
    public void Animate(float dt)
    {
        this.Stir(dt);
        if (dt > 0f)
        {
            this.Scene.Ease(dt, this.Storm.Flash);
        }
    }

    /// <summary>Makes what this frame's draw calls read.</summary>
    /// <param name="rich">The preset shows animals, shade and pools (Medium and up).</param>
    public SkyFrame Frame(bool rich)
    {
        SkyLight light = this.Scene.Light;
        ImpactFeelOptions feel = this.Feel;
        return new SkyFrame(
            this.Clock.AnimationTime,
            light.Night,
            light.NightDepth,
            light.Rain,
            this.Precipitation.SnowShare,
            light.BloodMoon,
            this.Report.Moon,
            this.Scene.Gloom,
            this.Storm.OverlayAlpha(in feel),
            rich,
            feel.ReduceFlashes,
            feel.ReduceMotion,
            this.Precipitation.FlockShare);
    }

    // What moves on frame time.
    private void Stir(float dt)
    {
        this.Clock.Animate(dt);
        float time = this.Clock.AnimationTime;
        this.Storm.Step(dt, time, this.Report.Weather == Contracts.Maps.WeatherKind.Thunder);
        this.Overhead.Rain.Advance(dt, WindField.Strength(time, this.Scene.Light.Rain), this.Feel.ReduceMotion);
    }
}
