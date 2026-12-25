// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.Desktop.Rendering.World;
using Carbon.Desktop.Rendering.World.Structures;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.Water;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.States;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;
using Silk.NET.OpenGL;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>
/// Time of day and weather, and the passes that render them: ambient light (a multiply pass tinting the whole view) and
/// point lights (an additive pass). What lies on the ground, falls from the sky or burns is drawn by the classes it calls.
/// </summary>
internal sealed class Atmosphere
{
    /// <summary>Multiplies the destination by the source colour: ambient tinting.</summary>
    public static readonly BlendState Multiply = new(
        BlendingFactor.DstColor,
        BlendingFactor.Zero,
        BlendingFactor.Zero,
        BlendingFactor.One);

    // Tighter passive aura at night so campfires, furnaces, glowing crystals, and lit interiors matter tactically (ADR-068).
    private const float LanternRadius = 110f;
    private const float LanternIntensity = 0.40f;
    private const float VisualBlendRate = 1.6f;
    private const float ForcedRainIntensity = 0.7f;
    private const float ThunderNightFloor = 0.4f;

    // The share of a light's brightness its one quad is drawn with: in the light map, and straight onto the scene (Low).
    private const float LightMapShare = 0.70f;
    private const float DirectShare = 0.45f;
    private const float RingShare = 0.25f;
    private const float Cell = 1.5f;
    private static readonly Vector2 s_lanternOffset = new(0f, -14f);
    private static readonly ColorRgba s_lantern = new(255, 206, 150);
    private static readonly Vector3 s_newMoonAmbient = new(0.055f, 0.065f, 0.115f);
    private static readonly Vector3 s_dungeonAmbient = new(0.045f, 0.052f, 0.082f);
    private static readonly Vector3 s_nightVisionDungeonAmbient = new(0.58f, 0.62f, 0.70f);
    private static readonly Vector3 s_nightVisionOverworldFloor = new(0.52f, 0.52f, 0.52f);
    private static readonly Vector3 s_fullMoonAmbient = new(0.26f, 0.31f, 0.48f);
    private static readonly Vector3 s_bloodMoonAmbient = new(0.27f, 0.08f, 0.10f);
    private static readonly Vector3 s_bloodWarningTint = new(1.12f, 0.72f, 0.68f);

    // Wide, gentle twilight keyframes so dusk and dawn evolve progressively without abrupt jumps (ADR-068).
    private static readonly (float Hour, Vector3 Light)[] s_ambient =
    [
        (0.0f, new Vector3(0.24f, 0.29f, 0.47f)),
        (3.8f, new Vector3(0.25f, 0.30f, 0.47f)),
        (4.8f, new Vector3(0.36f, 0.34f, 0.48f)),
        (5.8f, new Vector3(0.62f, 0.48f, 0.50f)),
        (6.8f, new Vector3(0.80f, 0.68f, 0.62f)),
        (8.2f, new Vector3(0.86f, 0.82f, 0.79f)),
        (9.5f, new Vector3(0.88f, 0.88f, 0.90f)),
        (15.8f, new Vector3(0.88f, 0.87f, 0.86f)),
        (17.0f, new Vector3(0.88f, 0.76f, 0.64f)),
        (18.1f, new Vector3(0.86f, 0.56f, 0.40f)),
        (19.1f, new Vector3(0.52f, 0.38f, 0.50f)),
        (20.3f, new Vector3(0.34f, 0.33f, 0.50f)),
        (21.6f, new Vector3(0.25f, 0.29f, 0.47f)),
        (24.0f, new Vector3(0.24f, 0.29f, 0.47f)),
    ];

    /// <summary>Initializes a new instance of the <see cref="Atmosphere"/> class.</summary>
    /// <param name="startHour">Hour of day at start (0..24).</param>
    /// <param name="dayLengthSeconds">Real seconds per in-game day.</param>
    /// <param name="forcedRain">Force rain on (true) or off (false), or follow the server's weather (null).</param>
    public Atmosphere(float startHour, float dayLengthSeconds, bool? forcedRain)
    {
        this.Hour = ((startHour % 24f) + 24f) % 24f;
        this.DayLength = dayLengthSeconds;
        _forcedRain = forcedRain;
    }

    private readonly bool? _forcedRain;
    private readonly Wilds _wilds = new();
    private readonly StationFires _fires = new();
    private readonly PillarLampRenderer _lamps = new();
    private readonly Precipitation _precipitation = new();
    private readonly RainField _rainField = new();
    private readonly SnowField _snowField = new();
    private readonly RainSplashes _splashes = new();

    // Animation clock: always advances with frame time, so rain falls, shade drifts and fireflies move online too.
    private float _anim;
    private float _precipitationClock;
    private bool _rich = true;

    // What the server said last: a lost connection does not change the sky over the player's head.
    private WeatherKind _serverWeather = WeatherKind.Clear;
    private float _serverRainIntensity;
    private float _lightningFlash;
    private float _nextLightningAt = 5f;
    private bool _visualInitialized;
    private Vector3 _targetAmbient = Vector3.One;
    private Vector3 _targetClearAmbient = Vector3.One;
    private Vector3 _clearAmbient = Vector3.One;
    private float _targetThunder;
    private float _thunder;
    private float _targetRain;
    private float _targetNightDepth;
    private float _targetEffectiveMoon = 1f;
    private float _targetBloodMoon;
    private float _targetBloodWarning;
    private WorldKind _worldKind = WorldKind.Overworld;

    /// <summary>Gets whether the local player currently has night vision (<c>effectId == 18</c>) active.</summary>
    public bool NightVisionActive { get; private set; }

    /// <summary>Updates whether night vision (<c>effectId == 18</c>) is active for ambient lifting.</summary>
    public void SetNightVision(bool active) => this.NightVisionActive = active;

    /// <summary>Sets the active world kind so dungeon zones lock into perpetual subterranean darkness (ADR-076).</summary>
    public void SetWorldKind(WorldKind kind)
    {
        if (_worldKind != kind)
        {
            _worldKind = kind;
            _visualInitialized = false;
        }
    }

    /// <summary>Gets the current hour of day (0..24).</summary>
    public float Hour { get; private set; }

    /// <summary>Gets the real seconds per in-game day.</summary>
    public float DayLength { get; }

    /// <summary>
    /// Gets how dark the hour is: 0 at noon, 1 at midnight. It follows the hour, the moon and night vision, not the rain or
    /// the lightning, and a thunderstorm only raises it to a dim 0.4.
    /// </summary>
    public float Night { get; private set; }

    /// <summary>Gets the active lunar phase.</summary>
    public MoonPhase MoonPhase { get; private set; } = MoonPhase.FullMoon;

    /// <summary>Gets the active or warning special nocturnal world event.</summary>
    public NightEventKind NightEvent { get; private set; }

    /// <summary>Gets the lifecycle phase of <see cref="NightEvent"/>.</summary>
    public NightEventPhase NightEventPhase { get; private set; }

    /// <summary>Gets the smooth twilight-to-midnight depth factor (<c>0..1</c>).</summary>
    public float NightDepth { get; private set; }

    /// <summary>Gets the smoothed effective moon illumination after cloud cover (<c>0..1</c>).</summary>
    public float EffectiveMoonIllumination { get; private set; } = 1f;

    /// <summary>Gets the smoothed Blood Moon active intensity (<c>0..1</c>).</summary>
    public float BloodMoonStrength { get; private set; }

    /// <summary>Gets the smoothed Blood Moon dusk warning intensity (<c>0..1</c>).</summary>
    public float BloodWarningStrength { get; private set; }

    /// <summary>Gets normalized nocturnal darkness (<c>0</c> = bright day/full clear sky, <c>1</c> = moonless black night).</summary>
    public float DarknessFactor { get; private set; }

    /// <summary>Synchronizes the local clock hour to an authoritative server hour.</summary>
    public void SyncToHour(float hour) =>
        this.Hour = ((hour % 24f) + 24f) % 24f;

    /// <summary>Synchronizes atmospheric weather and rain intensity from <c>WorldEnvironmentSync</c> (ADR-065).</summary>
    public void SyncWeather(WeatherKind? weather, float? rainIntensity)
    {
        _serverWeather = weather ?? _serverWeather;
        _serverRainIntensity = rainIntensity ?? _serverRainIntensity;
    }

    /// <summary>Synchronizes authoritative lunar phase and special night event state (ADR-068).</summary>
    public void SyncLunarAndEvent(MoonPhase? moonPhase, NightEventKind nightEvent, NightEventPhase nightEventPhase)
    {
        if (moonPhase is MoonPhase phase)
        {
            this.MoonPhase = phase;
            this.NightEvent = nightEvent;
            this.NightEventPhase = nightEventPhase;
        }
    }

    /// <summary>Gets the falling rain.</summary>
    internal RainField Falling => _rainField;

    /// <summary>Gets the current thunder lightning flash brightness (<c>0..1</c>).</summary>
    internal float LightningFlash => _lightningFlash;

    /// <summary>
    /// Gets or sets whether the thunderstorm's flashes are softened (<c>reduce_flashes</c>): the brightening of the ambient
    /// light and the rectangle over the view both use the hit flashes' reduced strength.
    /// </summary>
    public bool ReduceFlashes { get; set; }

    /// <summary>
    /// Gets or sets whether motion is reduced (<c>reduce_motion</c>): flames, rings and shade stand still, smoke and embers
    /// are gone and rain and snow fall straight down.
    /// </summary>
    public bool ReduceMotion { get; set; }

    /// <summary>Gets or sets the colour of the biome's ambient light (<see cref="BiomeMood.AmbientTint"/>).</summary>
    public Vector3 AmbientTint { get; set; } = Vector3.One;

    /// <summary>Gets or sets how much a landed lightning strike raises the ambient light now (0 = none).</summary>
    public float StrikeBoost { get; set; }

    /// <summary>Gets or sets what the water over a diver takes from the light (<see cref="DepthLight.For"/>).</summary>
    public DepthLight Depth { get; set; } = DepthLight.None;

    /// <summary>
    /// Gets the ambient light the scene is lit with: <see cref="Ambient"/> in the biome's colour, under the water above a
    /// diver, raised by a strike. Night vision holds its floor under water too.
    /// </summary>
    public Vector3 SceneAmbient
    {
        get
        {
            Vector3 light = this.Depth.Apply(this.Ambient * this.AmbientTint);
            if (this.Depth.IsSubmerged && this.NightVisionActive)
            {
                light = Vector3.Max(light, s_nightVisionOverworldFloor);
            }

            return light * (1f + this.StrikeBoost);
        }
    }

    /// <summary>
    /// Gets how much lamps and glows show: the night's darkness, or the dark of the water above a diver at any hour.
    /// </summary>
    public float Gloom => this.Depth.IsSubmerged ? MathF.Max(this.Night, DarknessOf(this.SceneAmbient)) : this.Night;

    // The thunderstorm flash as it is shown.
    private WildsSky WildSky => new(this.Night, this.NightDepth, this.Rain, this.BloodMoonStrength);

    private float ShownLightningFlash => new ImpactFeelOptions(ReduceFlashes: this.ReduceFlashes).ScaleFlash(_lightningFlash);

    /// <summary>Gets the opacity of the rectangle a thunderstorm flash lays over the view (0..140).</summary>
    internal byte FlashOverlayAlpha => (byte)Math.Clamp(MathF.Round(this.ShownLightningFlash * 115f), 0f, 140f);

    /// <summary>Gets the rain intensity 0..1.</summary>
    public float Rain { get; private set; }

    /// <summary>Gets the ambient light multiplier for the current hour and weather.</summary>
    public Vector3 Ambient { get; private set; } = Vector3.One;

    /// <summary>
    /// Advances only the animation clock (rain, splashes, shade drift, fireflies) by real frame time. Call it each frame
    /// while the server owns the hour: <see cref="Update"/> then runs with zero time so the hour and weather stay put.
    /// </summary>
    /// <param name="dt">Frame time in seconds.</param>
    public void Animate(float dt)
    {
        this.StepClock(dt);
        if (dt > 0f)
        {
            this.SmoothVisuals(dt);
        }
    }

    /// <summary>Gets the animation clock in seconds (what rain, shade and fireflies move with).</summary>
    internal float AnimationTime => _anim;

    /// <summary>Gets the clock birds and pollen motes fly by: the animation clock, so they keep moving online.</summary>
    internal float LifeClock => _anim;

    /// <summary>Advances the clock and the weather.</summary>
    public void Update(float dt)
    {
        this.StepClock(dt);
        if (dt > 0f && this.DayLength > 0f)
        {
            this.Hour = (this.Hour + (dt * 24f / this.DayLength)) % 24f;
        }

        if (_worldKind == WorldKind.Dungeon)
        {
            _lightningFlash = 0f;
            _targetThunder = 0f;
            _targetRain = 0f;
            _targetNightDepth = 1f;
            _targetEffectiveMoon = 0f;
            _targetBloodMoon = 0f;
            _targetBloodWarning = 0f;
            _targetAmbient = this.NightVisionActive ? s_nightVisionDungeonAmbient : s_dungeonAmbient;
            _targetClearAmbient = _targetAmbient;

            if (!_visualInitialized)
            {
                this.SnapVisuals();
                _visualInitialized = true;
            }
            else if (dt > 0f)
            {
                this.SmoothVisuals(dt);
            }

            return;
        }

        float rain = _forcedRain is bool forced
            ? (forced ? ForcedRainIntensity : 0f)
            : Math.Clamp(_serverRainIntensity, 0f, 1f);

        _targetRain = rain;
        float nightDepth = NightDepthAt(this.Hour);
        _targetNightDepth = nightDepth;

        float moonBase = ResolveVisualMoonBrightness(this.MoonPhase);
        float effectiveMoon = Math.Clamp(moonBase * (1f - (0.65f * rain)), 0f, 1f);
        _targetEffectiveMoon = effectiveMoon;

        float bloodActive = this.NightEvent == NightEventKind.BloodMoon && this.NightEventPhase == NightEventPhase.Active ? 1f : 0f;
        float bloodWarning = this.NightEvent == NightEventKind.BloodMoon && this.NightEventPhase == NightEventPhase.Warning ? 1f : 0f;
        _targetBloodMoon = bloodActive;
        _targetBloodWarning = bloodWarning;

        // The night is told apart from the weather: what lamps and sounds go by is the hour's light under a clear sky.
        _targetClearAmbient = this.HourLight(moonBase, nightDepth, bloodActive, bloodWarning);
        _targetThunder = _serverWeather == WeatherKind.Thunder ? 1f : 0f;

        Vector3 light = this.HourLight(effectiveMoon, nightDepth, bloodActive, bloodWarning, clear: false);
        light *= 1f - (0.28f * rain);                                // overcast
        light = Vector3.Lerp(light, light * new Vector3(0.9f, 0.95f, 1.05f), rain); // cooler
        if (_serverWeather == WeatherKind.Thunder)
        {
            light *= 0.85f;
        }

        float flash = this.ShownLightningFlash;
        if (flash > 0.01f)
        {
            light = Vector3.Lerp(light, new Vector3(1.1f, 1.15f, 1.25f), Math.Clamp(flash * 0.65f, 0f, 1f));
        }

        if (this.NightVisionActive)
        {
            light = Vector3.Max(light, s_nightVisionOverworldFloor);
        }

        _targetAmbient = light;

        if (!_visualInitialized)
        {
            this.SnapVisuals();
            _visualInitialized = true;
        }
        else if (dt > 0f)
        {
            this.SmoothVisuals(dt);
        }
    }

    private void StepClock(float dt)
    {
        _anim += dt;
        this.StepLightning(dt);
        _rainField.Advance(dt, WindField.Strength(_anim, this.Rain), this.ReduceMotion);
    }

    // The ambient light of the hour under the given moon, before rain, thunder and lightning darken or brighten it.
    private Vector3 HourLight(float moon, float nightDepth, float bloodActive, float bloodWarning, bool clear = true)
    {
        Vector3 lunarNight = Vector3.Lerp(s_newMoonAmbient, s_fullMoonAmbient, moon);
        if (bloodActive > 0f)
        {
            lunarNight = Vector3.Lerp(lunarNight, s_bloodMoonAmbient, bloodActive);
        }

        Vector3 light = Vector3.Lerp(SampleAmbient(this.Hour), lunarNight, nightDepth);
        if (bloodWarning > 0f)
        {
            float duskWeight = Math.Clamp(1f - (MathF.Abs(this.Hour - 18f) / 1.5f), 0.25f, 1f);
            light = Vector3.Lerp(light, light * s_bloodWarningTint, bloodWarning * duskWeight);
        }

        return clear && this.NightVisionActive ? Vector3.Max(light, s_nightVisionOverworldFloor) : light;
    }

    private void SnapVisuals()
    {
        _clearAmbient = _targetClearAmbient;
        _thunder = _targetThunder;
        this.Rain = _targetRain;
        this.NightDepth = _targetNightDepth;
        this.EffectiveMoonIllumination = _targetEffectiveMoon;
        this.BloodMoonStrength = _targetBloodMoon;
        this.BloodWarningStrength = _targetBloodWarning;
        this.Ambient = _targetAmbient;
        this.UpdateDerivedNightMetrics();
    }

    private void SmoothVisuals(float dt)
    {
        if (!_visualInitialized)
        {
            this.SnapVisuals();
            _visualInitialized = true;
            return;
        }

        float alpha = 1f - MathF.Exp(-VisualBlendRate * Math.Clamp(dt, 0f, 0.25f));
        _clearAmbient = Vector3.Lerp(_clearAmbient, _targetClearAmbient, alpha);
        _thunder += (_targetThunder - _thunder) * alpha;
        this.Rain += (_targetRain - this.Rain) * alpha;
        this.NightDepth += (_targetNightDepth - this.NightDepth) * alpha;
        this.EffectiveMoonIllumination += (_targetEffectiveMoon - this.EffectiveMoonIllumination) * alpha;
        this.BloodMoonStrength += (_targetBloodMoon - this.BloodMoonStrength) * alpha;
        this.BloodWarningStrength += (_targetBloodWarning - this.BloodWarningStrength) * alpha;

        // Lightning flash updates per frame instantaneously without damping away the crack.
        Vector3 targetWithFlash = _targetAmbient;
        this.Ambient = Vector3.Lerp(this.Ambient, targetWithFlash, _lightningFlash > 0.05f ? MathF.Max(alpha, 0.55f) : alpha);
        this.UpdateDerivedNightMetrics();
    }

    private void UpdateDerivedNightMetrics()
    {
        this.Night = MathF.Max(DarknessOf(_clearAmbient), ThunderNightFloor * _thunder);
        float moonDarkness = this.NightDepth * (1f - (this.EffectiveMoonIllumination * 0.72f));
        float bloodDarkness = this.NightDepth * 0.55f * this.BloodMoonStrength;
        this.DarknessFactor = Math.Clamp(MathF.Max(moonDarkness, bloodDarkness), 0f, 1f);
    }

    // 0 in full light, 1 once the light is as weak as deep night.
    private static float DarknessOf(Vector3 light) =>
        Math.Clamp((0.80f - ((light.X * 0.3f) + (light.Y * 0.55f) + (light.Z * 0.15f))) / 0.45f, 0f, 1f);

    private void StepLightning(float dt)
    {
        if (dt <= 0f)
        {
            return;
        }

        if (_lightningFlash > 0f)
        {
            _lightningFlash = MathF.Max(0f, _lightningFlash - (dt * 4.2f));
        }

        if (_serverWeather != WeatherKind.Thunder)
        {
            _lightningFlash = 0f;
            return;
        }

        if (_anim >= _nextLightningAt)
        {
            _lightningFlash = 0.85f;
            int salt = (int)(_anim * 10f);
            _nextLightningAt = _anim + 4.2f + (AmbientAnimator.Hash01(97u, salt) * 4.8f);
        }
    }

    /// <summary>
    /// Draws the shade of the clouds and of the birds on the ground (call right after the terrain, before props).
    /// </summary>
    public void DrawCloudShadows(GeometryBatch batch, float minX, float minY, float maxX, float maxY)
    {
        RectangleF view = new(minX, minY, maxX - minX, maxY - minY);
        if (_rich)
        {
            CloudShade.Draw(batch, in view, this.ReduceMotion ? 0f : _anim, this.Night, this.Rain);
        }

        AmbientLife.DrawBirdShadows(batch, this.LifeClock, new Vector2(minX, minY), new Vector2(maxX, maxY), AmbientLife.DayActivity(this.Night, this.Rain));
    }

    /// <summary>The ambient pass: multiplies the whole view by the light colour.</summary>
    public void DrawAmbient(GeometryBatch batch, float minX, float minY, float maxX, float maxY)
    {
        Vector3 l = this.SceneAmbient;
        if (l.X > 0.995f && l.Y > 0.995f && l.Z > 0.995f)
        {
            return;
        }

        ColorRgba c = new((byte)(Math.Clamp(l.X, 0f, 1f) * 255f), (byte)(Math.Clamp(l.Y, 0f, 1f) * 255f), (byte)(Math.Clamp(l.Z, 0f, 1f) * 255f), 255);
        batch.FillRectangle(new RectangleF(minX - 64f, minY - 64f, maxX - minX + 128f, maxY - minY + 128f), c);
    }

    /// <summary>
    /// The Low-preset light pass (additive over the darkened scene): one falloff quad per light, stronger the darker it is.
    /// A coreless light takes the plain ring, so that it does not veil the figure that carries it.
    /// </summary>
    public void DrawLights(SpriteBatch batch, ITexture lamp, ITexture ring, List<PointLight> lights)
    {
        float strength = MathF.Pow(this.Gloom, 1.3f);
        if (strength >= 0.02f)
        {
            DrawGlows(batch, lamp, ring, lights, strength, DirectShare);
        }
    }

    /// <summary>
    /// Returns whether any light in <paramref name="lights"/> will actually contribute to the light map this frame.
    /// </summary>
    public bool HasLightMapLights(List<PointLight> lights)
    {
        float strength = MathF.Pow(this.Gloom, 1.1f);
        if (strength < 0.02f)
        {
            return false;
        }

        Span<PointLight> span = CollectionsMarshal.AsSpan(lights);
        for (int i = 0; i < span.Length; i++)
        {
            if (span[i].Intensity * strength >= 0.02f)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The light-map pass (ADR-041): lights added into a map cleared to the ambient, which the composite multiplies over
    /// the scene. The map stores half the light, so these peaks (0.7 × intensity) light the scene up to about 1.4×.
    /// </summary>
    public void DrawLightMapLights(SpriteBatch batch, ITexture lamp, ITexture ring, List<PointLight> lights)
    {
        float strength = MathF.Pow(this.Gloom, 1.1f);
        if (strength >= 0.02f)
        {
            DrawGlows(batch, lamp, ring, lights, strength, LightMapShare);
        }
    }

    /// <summary>Gets the opacity of the quad of a light, and whether it is drawn with the plain ring.</summary>
    internal static (byte Alpha, bool Ring) QuadOf(in PointLight light, float strength, float share)
    {
        float k = light.Intensity * strength;
        float of = light.Coreless ? RingShare : share;
        return k < 0.02f ? ((byte)0, light.Coreless) : ((byte)Math.Clamp(255f * of * k, 0f, 255f), light.Coreless);
    }

    /// <summary>
    /// Draws what lies and burns on the ground in view — the splashes of the rain, the fires and lanterns, the wild things —
    /// and finds where everything else in the wilds lives this frame (call after the ground, before anything stands on it).
    /// Nothing lives in caves, and no rain falls there.
    /// </summary>
    public void DrawGroundLife(
        GeometryBatch batch, IWorldReadModel world, ChunkWorld2D chunkWorld, float tileSize, List<PointLight> lights, bool rich,
        float minX, float minY, float maxX, float maxY)
    {
        _rich = rich;
        RectangleF view = new(minX, minY, maxX - minX, maxY - minY);
        FireScene scene = new(
            _anim, WildPixels.Length(Cell, WildPixels.Of(batch)), this.Rain, rich && !this.ReduceMotion, !rich || this.ReduceMotion,
            this.ReduceFlashes, this.Gloom > 0.02f);
        RiftView rift = world.Rift;
        if (_worldKind == WorldKind.Dungeon)
        {
            _wilds.Clear();
            _fires.Draw(batch, chunkWorld, lights, in view, in scene);
            RiftTorchRenderer.Draw(batch, in rift, world.LocalPlayerInterpolatedPosition, lights, tileSize, in view, in scene);
            return;
        }

        _precipitation.Advance(_anim - _precipitationClock, chunkWorld, new Vector2((minX + maxX) * 0.5f, (minY + maxY) * 0.5f));
        _precipitationClock = _anim;
        WaterView water = world.LocalWater;
        WildsFrame frame = new(
            _anim, rich, water.SwimState == SwimState.Diving, new Vector2(minX, minY), new Vector2(maxX, maxY),
            world.LocalPlayerInterpolatedPosition);
        float moon = this.NightDepth * ResolveVisualMoonBrightness(this.MoonPhase);
        _wilds.DrawGround(
            batch, chunkWorld, tileSize, lights, in frame, MoonPools.Intensity(moon, this.Rain), this.ReduceFlashes, this.ReduceMotion);
        if (rich)
        {
            _splashes.Draw(batch, chunkWorld, in view, this.Rain * (1f - _precipitation.SnowShare), _anim);
        }

        _fires.Draw(batch, chunkWorld, lights, in view, in scene);
        _lamps.Draw(batch, chunkWorld, _worldKind, lights, in view, in scene, this.Gloom);
        RiftTorchRenderer.Draw(batch, in rift, world.LocalPlayerInterpolatedPosition, lights, tileSize, in view, in scene);
    }

    /// <summary>
    /// Adds the lit fireflies and the watching eyes as small lights, so they show in the light map, at the places
    /// <see cref="DrawOverlay"/> draws them.
    /// </summary>
    public void CollectFireflyLights(List<PointLight> lights)
    {
        WildsSky sky = this.WildSky;
        _wilds.CollectLights(lights, in sky, this.ReduceFlashes);
    }

    /// <summary>
    /// Adds the player's lantern at night: a small warm light at <paramref name="player"/> that keeps the hero and the
    /// ground at their feet readable, fading in with <see cref="Night"/>. Cosmetic only.
    /// </summary>
    internal void CollectPlayerLantern(List<PointLight> lights, Vector2 player)
    {
        ArgumentNullException.ThrowIfNull(lights);
        if (this.Night > 0.05f)
        {
            lights.Add(new PointLight(player + s_lanternOffset, LanternRadius, s_lantern, LanternIntensity * this.Night));
        }
    }

    /// <summary>
    /// Adds the player's resolved lantern, held torch, accessory lantern, or night-vision light at
    /// <paramref name="player"/> using <paramref name="profile"/>.
    /// </summary>
    public void CollectPlayerLantern(List<PointLight> lights, Vector2 player, in PlayerLightProfile profile, bool coreless = false)
    {
        ArgumentNullException.ThrowIfNull(lights);
        if (this.Night <= 0.05f && profile.Radius <= LanternRadius)
        {
            return;
        }

        float flicker = profile.Flicker && !this.ReduceFlashes
            ? 0.94f + (0.06f * MathF.Sin(_anim * 11.5f)) + (0.03f * MathF.Cos(_anim * 17.3f))
            : 1f;
        float strength = profile.Radius > LanternRadius ? profile.Intensity : profile.Intensity * this.Night;
        lights.Add(new PointLight(player + s_lanternOffset, profile.Radius * flicker, profile.Color, strength * flicker, coreless));
    }

    private static void DrawGlows(SpriteBatch batch, ITexture lamp, ITexture ring, List<PointLight> lights, float strength, float share)
    {
        Span<PointLight> span = CollectionsMarshal.AsSpan(lights);
        for (int i = 0; i < span.Length; i++)
        {
            ref readonly PointLight light = ref span[i];
            (byte alpha, bool coreless) = QuadOf(in light, strength, share);
            if (alpha == 0)
            {
                continue;
            }

            RectangleF rect = new(light.Position.X - light.Radius, light.Position.Y - light.Radius, light.Radius * 2f, light.Radius * 2f);
            batch.Draw(coreless ? ring : lamp, in rect, new ColorRgba(light.Color.R, light.Color.G, light.Color.B, alpha));
        }
    }

    /// <summary>Weather and life drawn on top: birds, rain or snow and night fireflies.</summary>
    public void DrawOverlay(GeometryBatch batch, float minX, float minY, float maxX, float maxY, Vector2 player)
    {
        _ = player; // the hub hands the hero's place over; nothing overhead makes way for the hero any more
        AmbientLife.DrawSky(batch, this.LifeClock, new Vector2(minX, minY), new Vector2(maxX, maxY), AmbientLife.DayActivity(this.Night, this.Rain));

        if (this.Rain > 0.02f)
        {
            RectangleF view = new(minX, minY, maxX - minX, maxY - minY);
            float snow = _precipitation.SnowShare;
            _rainField.Draw(
                batch, in view, this.Rain * (1f - snow), _anim, _rich && !this.ReduceMotion, _rich ? RainField.Streaks : RainField.LowStreaks);
            _snowField.Draw(batch, in view, this.Rain * snow, _anim, this.ReduceMotion, _rich ? SnowField.Flakes : SnowField.LowFlakes);
        }

        byte flashAlpha = this.FlashOverlayAlpha;
        if (flashAlpha > 2)
        {
            batch.FillRectangle(
                new RectangleF(minX - 64f, minY - 64f, maxX - minX + 128f, maxY - minY + 128f),
                new ColorRgba(210, 228, 255, flashAlpha));
        }

        WildsSky sky = this.WildSky;
        _wilds.DrawAbove(batch, in sky, this.ReduceFlashes, this.ReduceMotion);
    }

    private static float ResolveVisualMoonBrightness(MoonPhase phase) => phase switch
    {
        MoonPhase.FullMoon => 1f,
        MoonPhase.WaningGibbous or MoonPhase.WaxingGibbous => 0.75f,
        MoonPhase.LastQuarter or MoonPhase.FirstQuarter => 0.50f,
        MoonPhase.WaningCrescent or MoonPhase.WaxingCrescent => 0.25f,
        MoonPhase.NewMoon or _ => 0f,
    };

    /// <summary>Gets how far into the night an hour is: 0 by day, 1 from late evening to before dawn.</summary>
    /// <param name="hour">Hour of day.</param>
    /// <returns>The night depth, 0..1.</returns>
    internal static float NightDepthAt(float hour)
    {
        float h = ((hour % 24f) + 24f) % 24f;
        if (h < 3.8f || h >= 21.6f)
        {
            return 1f;
        }

        if (h < 7.5f)
        {
            float t = (h - 3.8f) / 3.7f;
            return 1f - (t * t * (3f - (2f * t)));
        }

        if (h < 17.2f)
        {
            return 0f;
        }

        float duskT = (h - 17.2f) / 4.4f;
        return duskT * duskT * (3f - (2f * duskT));
    }

    private static Vector3 SampleAmbient(float hour)
    {
        for (int i = 0; i + 1 < s_ambient.Length; i++)
        {
            (float h0, Vector3 l0) = s_ambient[i];
            (float h1, Vector3 l1) = s_ambient[i + 1];
            if (hour >= h0 && hour <= h1)
            {
                float t = (hour - h0) / (h1 - h0);
                float smooth = t * t * (3f - (2f * t));
                return Vector3.Lerp(l0, l1, (0.6f * t) + (0.4f * smooth));
            }
        }

        return Vector3.One;
    }
}
