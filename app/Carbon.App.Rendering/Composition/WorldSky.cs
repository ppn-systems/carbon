// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.Configuration.Profiles;
using Carbon.App.Rendering.Atmospherics;
using Carbon.App.Rendering.Atmospherics.Weather;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.App.Rendering.Common.Mines;
using Carbon.App.Rendering.World.Structures.Lighting;
using Carbon.App.Rendering.World.Underground;
using Carbon.App.Rendering.World.Weathering;
using Carbon.Contracts.Common.Worlds;

namespace Carbon.App.Rendering.Composition;

/// <summary>
/// The parts of the sky of one world view and the order they move in: the clock, the thunderstorm, the rain and then the
/// light. A pass takes the part it asks.
/// </summary>
internal sealed class WorldSky
{
    private readonly bool _forcedRain;
    private readonly WindClock _windClock = new();
    private WorldKind _kind = WorldKind.Overworld;

    /// <summary>Initializes a new instance of the <see cref="WorldSky"/> class.</summary>
    /// <param name="startHour">Hour of day at start (0..24).</param>
    /// <param name="dayLengthSeconds">Real seconds per in-game day.</param>
    /// <param name="forcedRain">Force rain on (true) or off (false), or follow the server's weather (null).</param>
    /// <param name="past">A weather the ground has had before the first frame, for captures.</param>
    public WorldSky(float startHour, float dayLengthSeconds, bool? forcedRain, WeatherPast? past = null)
    {
        _forcedRain = forcedRain is not null;
        this.Memory = new WeatherMemory(past);
        this.Clock = new DayClock(startHour, dayLengthSeconds);
        this.Report = new SkyReport(forcedRain);
        OutpostAmbience outposts = new();
        this.Ground = new GroundSky(this.Wilds, this.Arrival, outposts);
        this.Overhead = new OverheadSky(this.Wilds, outposts);
    }

    /// <summary>Gets where under the ground the hero stands and since when.</summary>
    public UndergroundArrival Arrival { get; } = new();

    /// <summary>Gets the clock of the day.</summary>
    public DayClock Clock { get; }

    /// <summary>Gets what the server said last.</summary>
    public SkyReport Report { get; }

    /// <summary>Gets what the weather has left on the ground.</summary>
    public WeatherMemory Memory { get; }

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

    /// <summary>Gets the wind of this frame.</summary>
    public WindField Wind => new(_windClock.Time, this.Scene.Light.Rain);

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
        _windClock.Advance(frameDt, said.Seconds);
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

        // A word is a message of the server, or a forced weather; before one the ground keeps what it has.
        bool word = said.Weather is not null || _forcedRain;
        this.Memory.Advance(
            _kind, word ? this.Report.Rain : null, frameDt, said.Hour ?? this.Clock.Hour, said.Night ?? (this.Scene.Light.Night > 0.4f));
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
            this.Report.Weather == Contracts.Maps.Environment.WeatherKind.Thunder,
            this.Storm.ShownFlash(in feel),
            this.Scene.NightVisionActive,
            this.Arrival.Spot.Place is UndergroundPlace.RiftRoom or UndergroundPlace.TowerArena,
            this.Arrival.Spot.Mine,
            this.Arrival.Spot.Place == UndergroundPlace.Deep ? this.Arrival.Spot.Region : null)));
        this.Scene.Underground = _kind == WorldKind.Dungeon;
        this.Scene.Arrival = _kind == WorldKind.Dungeon ? ArrivalCurve.Brightness(this.Arrival.Age, feel.ReduceFlashes) : 1f;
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
            this.Wind,
            this.Precipitation.FlockShare,
            this.Memory.Now);
    }

    // What moves on frame time.
    private void Stir(float dt)
    {
        this.Clock.Animate(dt);
        float time = this.Clock.AnimationTime;
        this.Storm.Step(dt, time, this.Report.Weather == Contracts.Maps.Environment.WeatherKind.Thunder);
        this.Overhead.Rain.Advance(dt, this.Wind.Strength, this.Feel.ReduceMotion);
    }
}
