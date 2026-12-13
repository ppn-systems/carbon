// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps;
using Carbon.Desktop.Abstractions.StatusEffects;
using Carbon.Desktop.Abstractions.World;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.States;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Silk.NET.OpenGL;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>
/// Time of day, weather and the passes that render them: ambient light (a multiply pass tinting the
/// whole view), point lights (an additive pass), drifting clouds and their shadows, rain and night
/// fireflies.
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
    private const uint HandTorchItemId = 353u;
    private const uint IronLanternItemId = 354u;
    private const uint SoulLanternItemId = 355u;
    private const ushort NightVisionEffectId = 18;
    private const float NightVisionMinRadius = 310f;
    private static readonly Vector2 s_lanternOffset = new(0f, -14f);
    private static readonly ColorRgba s_lantern = new(255, 206, 150);
    private static readonly ColorRgba s_handTorchColor = new(255, 182, 92);
    private static readonly ColorRgba s_ironLanternColor = new(255, 224, 138);
    private static readonly ColorRgba s_soulLanternColor = new(170, 242, 255);
    private static readonly ColorRgba s_nightVisionLightColor = new(210, 232, 255);
    private static readonly ColorRgba s_fireflyNormal = new(214, 240, 120);
    private static readonly ColorRgba s_fireflyBlood = new(244, 72, 72);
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
    /// <param name="forcedRain">Force rain on (true), off (false) or follow the weather cycle (null).</param>
    public Atmosphere(float startHour, float dayLengthSeconds, bool? forcedRain)
    {
        this.Hour = ((startHour % 24f) + 24f) % 24f;
        this.DayLength = dayLengthSeconds;
        _forcedRain = forcedRain;
    }

    private readonly bool? _forcedRain;
    private readonly CloudField _clouds = new();
    // Weather clock: advances only with the local day cycle (frozen while the server owns the hour, as before).
    private float _time;

    // Animation clock: always advances with frame time, so rain falls, clouds drift and fireflies move online too.
    private float _anim;
    private WeatherKind? _serverWeather;
    private float? _serverRainIntensity;
    private float _lightningFlash;
    private float _nextLightningAt = 5f;
    private bool _visualInitialized;
    private Vector3 _targetAmbient = Vector3.One;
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

    /// <summary>Gets how dark it is: 0 at noon, 1 at midnight.</summary>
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
        _serverWeather = weather;
        _serverRainIntensity = rainIntensity;
    }

    /// <summary>Synchronizes authoritative lunar phase and special night event state (ADR-068).</summary>
    public void SyncLunarAndEvent(MoonPhase? moonPhase, NightEventKind nightEvent, NightEventPhase nightEventPhase)
    {
        this.MoonPhase = moonPhase ?? MoonPhase.FullMoon;
        this.NightEvent = nightEvent;
        this.NightEventPhase = nightEventPhase;
    }

    /// <summary>Gets the current thunder lightning flash brightness (<c>0..1</c>).</summary>
    internal float LightningFlash => _lightningFlash;

    /// <summary>Gets the rain intensity 0..1.</summary>
    public float Rain { get; private set; }

    /// <summary>Gets the ambient light multiplier for the current hour and weather.</summary>
    public Vector3 Ambient { get; private set; } = Vector3.One;

    /// <summary>
    /// Advances only the animation clock (rain, splashes, cloud drift, fireflies) by real frame time. Call it each frame
    /// while the server owns the hour: <see cref="Update"/> then runs with zero time so the hour and weather stay put.
    /// </summary>
    /// <param name="dt">Frame time in seconds.</param>
    public void Animate(float dt)
    {
        _anim += dt;
        this.StepLightning(dt);
        if (dt > 0f)
        {
            this.SmoothVisuals(dt);
        }
    }

    /// <summary>Gets the animation clock in seconds (what rain, clouds and fireflies move with).</summary>
    public float AnimationTime => _anim;

    /// <summary>Gets the clock birds and pollen motes fly by: the animation clock, so they keep moving online.</summary>
    internal float LifeClock => _anim;

    /// <summary>Advances the clock and the weather.</summary>
    public void Update(float dt)
    {
        _time += dt;
        _anim += dt;
        this.StepLightning(dt);
        if (dt > 0f && this.DayLength > 0f)
        {
            this.Hour = (this.Hour + (dt * 24f / this.DayLength)) % 24f;
        }

        if (_worldKind == WorldKind.Dungeon)
        {
            _lightningFlash = 0f;
            _targetRain = 0f;
            _targetNightDepth = 1f;
            _targetEffectiveMoon = 0f;
            _targetBloodMoon = 0f;
            _targetBloodWarning = 0f;
            _targetAmbient = this.NightVisionActive ? s_nightVisionDungeonAmbient : s_dungeonAmbient;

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

        // Weather: a slow, smooth cycle; showers take about a quarter of the time (skip trig when overridden).
        float rain;
        if (_forcedRain is bool forcedRain)
        {
            rain = forcedRain ? 1f : 0f;
        }
        else if (_serverRainIntensity is float serverRain)
        {
            rain = Math.Clamp(serverRain, 0f, 1f);
        }
        else
        {
            float w = (MathF.Sin(_time * 0.011f) * 0.6f) + (MathF.Sin((_time * 0.027f) + 1.3f) * 0.4f);
            rain = Math.Clamp((w - 0.45f) / 0.25f, 0f, 1f);
        }

        _targetRain = rain;
        float nightDepth = ComputeNightDepth(this.Hour);
        _targetNightDepth = nightDepth;

        float moonBase = ResolveVisualMoonBrightness(this.MoonPhase);
        float effectiveMoon = Math.Clamp(moonBase * (1f - (0.65f * rain)), 0f, 1f);
        _targetEffectiveMoon = effectiveMoon;

        float bloodActive = this.NightEvent == NightEventKind.BloodMoon && this.NightEventPhase == NightEventPhase.Active ? 1f : 0f;
        float bloodWarning = this.NightEvent == NightEventKind.BloodMoon && this.NightEventPhase == NightEventPhase.Warning ? 1f : 0f;
        _targetBloodMoon = bloodActive;
        _targetBloodWarning = bloodWarning;

        Vector3 lunarNight = Vector3.Lerp(s_newMoonAmbient, s_fullMoonAmbient, effectiveMoon);
        if (bloodActive > 0f)
        {
            lunarNight = Vector3.Lerp(lunarNight, s_bloodMoonAmbient, bloodActive);
        }

        Vector3 light = SampleAmbient(this.Hour);
        light = Vector3.Lerp(light, lunarNight, nightDepth);
        if (bloodWarning > 0f)
        {
            float duskWeight = Math.Clamp(1f - (MathF.Abs(this.Hour - 18f) / 1.5f), 0.25f, 1f);
            light = Vector3.Lerp(light, light * s_bloodWarningTint, bloodWarning * duskWeight);
        }

        light *= 1f - (0.28f * rain);                                // overcast
        light = Vector3.Lerp(light, light * new Vector3(0.9f, 0.95f, 1.05f), rain); // cooler
        if (_serverWeather == WeatherKind.Thunder)
        {
            light *= 0.85f;
        }

        if (_lightningFlash > 0.01f)
        {
            light = Vector3.Lerp(light, new Vector3(1.1f, 1.15f, 1.25f), Math.Clamp(_lightningFlash * 0.65f, 0f, 1f));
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

    private void SnapVisuals()
    {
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
        float luminance = (this.Ambient.X * 0.3f) + (this.Ambient.Y * 0.55f) + (this.Ambient.Z * 0.15f);
        this.Night = Math.Clamp((0.80f - luminance) / 0.45f, 0f, 1f);
        float moonDarkness = this.NightDepth * (1f - (this.EffectiveMoonIllumination * 0.72f));
        float bloodDarkness = this.NightDepth * 0.55f * this.BloodMoonStrength;
        this.DarknessFactor = Math.Clamp(MathF.Max(moonDarkness, bloodDarkness), 0f, 1f);
    }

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
    /// Updates the clouds for this frame and draws their shadows on the ground (call right after the
    /// terrain, before props).
    /// </summary>
    public void DrawCloudShadows(GeometryBatch batch, float minX, float minY, float maxX, float maxY)
    {
        this.UpdateClouds(minX, minY, maxX, maxY);
        _clouds.DrawShadows(batch, this.Hour, this.Night, this.Rain);
        AmbientLife.DrawBirdShadows(batch, this.LifeClock, new Vector2(minX, minY), new Vector2(maxX, maxY), AmbientLife.DayActivity(this.Night, this.Rain));
    }

    /// <summary>The ambient pass: multiplies the whole view by the light colour.</summary>
    public void DrawAmbient(GeometryBatch batch, float minX, float minY, float maxX, float maxY)
    {
        Vector3 l = this.Ambient;
        if (l.X > 0.995f && l.Y > 0.995f && l.Z > 0.995f)
        {
            return;
        }

        ColorRgba c = new((byte)(Math.Clamp(l.X, 0f, 1f) * 255f), (byte)(Math.Clamp(l.Y, 0f, 1f) * 255f), (byte)(Math.Clamp(l.Z, 0f, 1f) * 255f), 255);
        batch.FillRectangle(new RectangleF(minX - 64f, minY - 64f, maxX - minX + 128f, maxY - minY + 128f), c);
    }

    /// <summary>
    /// The Low-preset light pass (additive over the darkened scene): two radial-gradient fans per light give a soft,
    /// peaked falloff, stronger the darker it is.
    /// </summary>
    public void DrawLights(GeometryBatch batch, List<PointLight> lights)
    {
        // Lights only matter once the day dims; at noon they vanish entirely.
        float strength = MathF.Pow(this.Night, 1.3f);
        if (strength < 0.02f)
        {
            return;
        }

        DrawGlows(batch, lights, strength, 0.25f, 0.20f);
    }

    /// <summary>
    /// Textured-quad variant of <see cref="DrawLights(GeometryBatch, List{PointLight})"/> using a pre-baked radial
    /// falloff LUT (2 quads = 4 triangles per light instead of 2 radial fans).
    /// </summary>
    public void DrawLights(SpriteBatch batch, ITexture radialGlow, List<PointLight> lights)
    {
        float strength = MathF.Pow(this.Night, 1.3f);
        if (strength < 0.02f)
        {
            return;
        }

        DrawGlows(batch, radialGlow, lights, strength, 0.25f, 0.20f);
    }

    /// <summary>
    /// Returns whether any light in <paramref name="lights"/> will actually contribute to the light map this frame.
    /// </summary>
    public bool HasLightMapLights(List<PointLight> lights)
    {
        float strength = MathF.Pow(this.Night, 1.1f);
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
    /// The light-map pass (ADR-041): lights added into a map cleared to the ambient, which the composite multiplies
    /// over the scene. The map stores half the light, so these peaks (0.7 × intensity) light the scene up to about 1.4×.
    /// </summary>
    public void DrawLightMapLights(GeometryBatch batch, List<PointLight> lights)
    {
        float strength = MathF.Pow(this.Night, 1.1f);
        if (strength < 0.02f)
        {
            return;
        }

        DrawGlows(batch, lights, strength, 0.40f, 0.30f);
    }

    /// <summary>
    /// Textured-quad variant of <see cref="DrawLightMapLights(GeometryBatch, List{PointLight})"/> using a pre-baked
    /// radial falloff LUT.
    /// </summary>
    public void DrawLightMapLights(SpriteBatch batch, ITexture radialGlow, List<PointLight> lights)
    {
        float strength = MathF.Pow(this.Night, 1.1f);
        if (strength < 0.02f)
        {
            return;
        }

        DrawGlows(batch, radialGlow, lights, strength, 0.40f, 0.30f);
    }

    /// <summary>
    /// Adds the night fireflies near <paramref name="player"/> as small lights, so they light the ground in the light
    /// map. Same positions and pulse as the dots <see cref="DrawOverlay"/> draws.
    /// </summary>
    public void CollectFireflyLights(List<PointLight> lights, Vector2 player)
    {
        float fade = this.FireflyFade();
        if (fade <= 0f)
        {
            return;
        }

        ColorRgba fireflyColor = this.BloodMoonStrength > 0.05f
            ? new ColorRgba(
                (byte)Math.Clamp(s_fireflyNormal.R + ((s_fireflyBlood.R - s_fireflyNormal.R) * this.BloodMoonStrength), 0f, 255f),
                (byte)Math.Clamp(s_fireflyNormal.G + ((s_fireflyBlood.G - s_fireflyNormal.G) * this.BloodMoonStrength), 0f, 255f),
                (byte)Math.Clamp(s_fireflyNormal.B + ((s_fireflyBlood.B - s_fireflyNormal.B) * this.BloodMoonStrength), 0f, 255f),
                255)
            : s_fireflyNormal;
        for (int i = 0; i < FireflyCount; i++)
        {
            (Vector2 p, float glow) = this.Firefly(i, player);
            lights.Add(new PointLight(p, 34f, fireflyColor, 0.55f * glow * fade));
        }
    }

    /// <summary>
    /// Resolves the local player's zero-allocation <see cref="PlayerLightProfile"/> from the active hotbar item,
    /// accessory slots (<see cref="PlayerInventoryLayout.Accessory1Slot"/> and
    /// <see cref="PlayerInventoryLayout.Accessory2Slot"/>), and active <c>night_vision</c> (<c>18</c>) status effect.
    /// </summary>
    public static PlayerLightProfile ResolvePlayerLightProfile(IWorldReadModel world)
    {
        ArgumentNullException.ThrowIfNull(world);

        float radius = LanternRadius;
        ColorRgba color = s_lantern;
        float intensity = LanternIntensity;
        bool flicker = false;
        bool hasEquippedLight = false;

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);

        uint hotbarItemId = world.SelectedHotbarSlot < PlayerInventoryLayout.HotbarCount
            ? slots[world.SelectedHotbarSlot].ItemId
            : 0u;
        TrySelectStrongerLight(hotbarItemId, ref radius, ref color, ref intensity, ref flicker, ref hasEquippedLight);
        TrySelectStrongerLight(slots[PlayerInventoryLayout.Accessory1Slot].ItemId, ref radius, ref color, ref intensity, ref flicker, ref hasEquippedLight);
        TrySelectStrongerLight(slots[PlayerInventoryLayout.Accessory2Slot].ItemId, ref radius, ref color, ref intensity, ref flicker, ref hasEquippedLight);

        bool hasNightVision = false;
        IReadOnlyList<LocalStatusEffect> effects = world.LocalStatusEffects;
        for (int i = 0; i < effects.Count; i++)
        {
            if (effects[i].EffectId == NightVisionEffectId)
            {
                hasNightVision = true;
                break;
            }
        }

        if (hasNightVision)
        {
            if (radius < NightVisionMinRadius)
            {
                radius = NightVisionMinRadius;
                if (!hasEquippedLight)
                {
                    color = s_nightVisionLightColor;
                }
            }

            intensity = MathF.Max(intensity, 0.82f);
        }

        return new PlayerLightProfile(radius, color, intensity, flicker, hasNightVision);
    }

    /// <summary>
    /// Adds the player's lantern at night: a small warm light at <paramref name="player"/> that keeps the hero and the
    /// ground at their feet readable, fading in with <see cref="Night"/>. Cosmetic only.
    /// </summary>
    public void CollectPlayerLantern(List<PointLight> lights, Vector2 player)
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
    public void CollectPlayerLantern(List<PointLight> lights, Vector2 player, in PlayerLightProfile profile)
    {
        ArgumentNullException.ThrowIfNull(lights);
        if (this.Night <= 0.05f && profile.Radius <= LanternRadius)
        {
            return;
        }

        float flicker = profile.Flicker
            ? 0.94f + (0.06f * MathF.Sin(_anim * 11.5f)) + (0.03f * MathF.Cos(_anim * 17.3f))
            : 1f;
        float strength = profile.Radius > LanternRadius ? profile.Intensity : profile.Intensity * this.Night;
        lights.Add(new PointLight(player + s_lanternOffset, profile.Radius * flicker, profile.Color, strength * flicker));
    }

    private static void TrySelectStrongerLight(
        uint itemId,
        ref float bestRadius,
        ref ColorRgba bestColor,
        ref float bestIntensity,
        ref bool bestFlicker,
        ref bool hasEquippedLight)
    {
        if (!TryGetHandheldLightSpec(itemId, out float radius, out ColorRgba color, out float intensity, out bool flicker))
        {
            return;
        }

        if (radius > bestRadius)
        {
            bestRadius = radius;
            bestColor = color;
            bestIntensity = intensity;
            bestFlicker = flicker;
            hasEquippedLight = true;
        }
    }

    internal static bool TryGetHandheldLightSpec(
        uint itemId,
        out float radius,
        out ColorRgba color,
        out float intensity,
        out bool flicker)
    {
        switch (itemId)
        {
            case HandTorchItemId:
                radius = 210f;
                color = s_handTorchColor;
                intensity = 0.86f;
                flicker = true;
                return true;
            case IronLanternItemId:
                radius = 265f;
                color = s_ironLanternColor;
                intensity = 0.92f;
                flicker = false;
                return true;
            case SoulLanternItemId:
                radius = 315f;
                color = s_soulLanternColor;
                intensity = 0.98f;
                flicker = false;
                return true;
            default:
                radius = 0f;
                color = default;
                intensity = 0f;
                flicker = false;
                return false;
        }
    }

    private static void DrawGlows(GeometryBatch batch, List<PointLight> lights, float strength, float outerShare, float coreShare)
    {
        Span<PointLight> span = CollectionsMarshal.AsSpan(lights);
        for (int i = 0; i < span.Length; i++)
        {
            ref readonly PointLight light = ref span[i];
            float k = light.Intensity * strength;
            if (k < 0.02f)
            {
                continue;
            }

            ColorRgba rim = new(light.Color.R, light.Color.G, light.Color.B, 0);
            byte outer = (byte)Math.Clamp(255f * outerShare * k, 0f, 255f);
            byte core = (byte)Math.Clamp(255f * coreShare * k, 0f, 255f);
            int outerSegs = light.Radius < 45f ? 12 : 24;
            int coreSegs = light.Radius < 45f ? 8 : 16;
            batch.FillRadialGradient(light.Position, light.Radius, new ColorRgba(light.Color.R, light.Color.G, light.Color.B, outer), rim, outerSegs);
            batch.FillRadialGradient(light.Position, light.Radius * 0.45f, new ColorRgba(light.Color.R, light.Color.G, light.Color.B, core), rim, coreSegs);
        }
    }

    private static void DrawGlows(SpriteBatch batch, ITexture radialGlow, List<PointLight> lights, float strength, float outerShare, float coreShare)
    {
        Span<PointLight> span = CollectionsMarshal.AsSpan(lights);
        for (int i = 0; i < span.Length; i++)
        {
            ref readonly PointLight light = ref span[i];
            float k = light.Intensity * strength;
            if (k < 0.02f)
            {
                continue;
            }

            byte outer = (byte)Math.Clamp(255f * outerShare * k, 0f, 255f);
            byte core = (byte)Math.Clamp(255f * coreShare * k, 0f, 255f);

            float outerRadius = light.Radius;
            RectangleF outerRect = new(
                light.Position.X - outerRadius,
                light.Position.Y - outerRadius,
                outerRadius * 2f,
                outerRadius * 2f);
            batch.Draw(radialGlow, in outerRect, new ColorRgba(light.Color.R, light.Color.G, light.Color.B, outer));

            float coreRadius = outerRadius * 0.45f;
            RectangleF coreRect = new(
                light.Position.X - coreRadius,
                light.Position.Y - coreRadius,
                coreRadius * 2f,
                coreRadius * 2f);
            batch.Draw(radialGlow, in coreRect, new ColorRgba(light.Color.R, light.Color.G, light.Color.B, core));
        }
    }

    /// <summary>Weather and life drawn on top: thin clouds, rain, splashes and night fireflies.</summary>
    public void DrawOverlay(GeometryBatch batch, float minX, float minY, float maxX, float maxY, Vector2 player)
    {
        _clouds.DrawClouds(batch, this.Hour, this.Night, this.Rain, player);
        AmbientLife.DrawSky(batch, this.LifeClock, new Vector2(minX, minY), new Vector2(maxX, maxY), AmbientLife.DayActivity(this.Night, this.Rain));

        if (this.Rain > 0.02f)
        {
            this.DrawRain(batch, minX, minY, maxX, maxY);
        }

        if (_lightningFlash > 0.02f)
        {
            byte flashAlpha = (byte)Math.Clamp(MathF.Round(_lightningFlash * 115f), 0f, 140f);
            batch.FillRectangle(
                new RectangleF(minX - 64f, minY - 64f, maxX - minX + 128f, maxY - minY + 128f),
                new ColorRgba(210, 228, 255, flashAlpha));
        }

        float fade = this.FireflyFade();
        if (fade > 0f)
        {
            float blood = this.BloodMoonStrength;
            byte haloR = (byte)Math.Clamp(253f + ((239f - 253f) * blood), 0f, 255f);
            byte haloG = (byte)Math.Clamp(230f + ((68f - 230f) * blood), 0f, 255f);
            byte haloB = (byte)Math.Clamp(138f + ((68f - 138f) * blood), 0f, 255f);
            byte coreR = (byte)Math.Clamp(255f + ((254f - 255f) * blood), 0f, 255f);
            byte coreG = (byte)Math.Clamp(250f + ((140f - 250f) * blood), 0f, 255f);
            byte coreB = (byte)Math.Clamp(200f + ((120f - 200f) * blood), 0f, 255f);

            // Fireflies (or crimson embers during a Blood Moon) around the player at night
            for (int i = 0; i < FireflyCount; i++)
            {
                (Vector2 p, float glow) = this.Firefly(i, player);
                batch.FillCircle(p, 8f, new ColorRgba(haloR, haloG, haloB, (byte)(45 * glow * fade)), 10);
                batch.FillCircle(p, 1.8f, new ColorRgba(coreR, coreG, coreB, (byte)((120 + (130 * glow)) * fade)), 6);
            }
        }
    }

    private const int FireflyCount = 26;

    // 0 by day and in heavy rain, rising to 1 deep in the night.
    private float FireflyFade() =>
        this.Night > 0.4f && this.Rain < 0.5f ? (this.Night - 0.4f) / 0.6f * (1f - (this.Rain * 2f)) : 0f;

    private (Vector2 Position, float Glow) Firefly(int i, Vector2 player)
    {
        float t = _anim * (0.18f + (AmbientAnimator.Hash01(51u, i) * 0.2f));
        Vector2 home = new(
            (MathF.Floor(player.X / 600f) * 600f) + (AmbientAnimator.Hash01(52u, i) * 1200f) - 300f,
            (MathF.Floor(player.Y / 600f) * 600f) + (AmbientAnimator.Hash01(53u, i) * 900f) - 200f);
        Vector2 p = home + new Vector2(MathF.Sin(t + i) * 60f, MathF.Cos((t * 1.4f) + (i * 0.7f)) * 40f);
        float glow = 0.5f + (0.5f * MathF.Sin((_anim * 3.5f) + (i * 2.1f)));
        return (p, glow);
    }

    /// <summary>Gets the top of rain streak <paramref name="i"/> in a view, falling with the animation clock.</summary>
    internal Vector2 RainStreak(int i, float minX, float minY, float width, float height)
    {
        float speed = 0.9f + (AmbientAnimator.Hash01(61u, i) * 0.5f);
        float phase = AmbientAnimator.Frac((_anim * speed * 1.6f) + AmbientAnimator.Hash01(62u, i));
        float x = minX + (AmbientAnimator.Frac(AmbientAnimator.Hash01(63u, i) + (phase * 0.12f)) * width);
        return new Vector2(x, minY + (phase * height));
    }

    /// <summary>Gets the clouds of the last <see cref="UpdateClouds"/>.</summary>
    internal CloudField Clouds => _clouds;

    /// <summary>Works out the clouds alive around the view for this frame, drifting with the animation clock.</summary>
    internal void UpdateClouds(float minX, float minY, float maxX, float maxY) =>
        _clouds.Update(_anim, this.Rain, minX, minY, maxX, maxY);

    private void DrawRain(GeometryBatch batch, float minX, float minY, float maxX, float maxY)
    {
        float w = maxX - minX;
        float h = maxY - minY;
        int drops = (int)(260 * this.Rain);
        ColorRgba streak = new(200, 214, 236, (byte)(150 * this.Rain));
        for (int i = 0; i < drops; i++)
        {
            Vector2 head = this.RainStreak(i, minX, minY, w, h);
            batch.DrawLine(head, new Vector2(head.X - 4f, head.Y + 16f), streak, 1.3f);
        }

        // Splash rings on the ground
        int splashes = (int)(70 * this.Rain);
        for (int i = 0; i < splashes; i++)
        {
            float phase = AmbientAnimator.Frac((_anim * 2.2f) + AmbientAnimator.Hash01(64u, i));
            int cycle = (int)((_anim * 2.2f) + AmbientAnimator.Hash01(64u, i));
            float x = minX + (AmbientAnimator.Hash01(65u, i + (cycle * 97)) * w);
            float y = minY + (AmbientAnimator.Hash01(66u, i + (cycle * 89)) * h);
            float r = 2f + (phase * 7f);
            batch.DrawRectangle(new RectangleF(x - r, y - (r * 0.4f), r * 2f, r * 0.8f), new ColorRgba(220, 232, 250, (byte)(120 * (1f - phase) * this.Rain)), 1f);
        }
    }

    private static float ResolveVisualMoonBrightness(MoonPhase phase) => phase switch
    {
        MoonPhase.FullMoon => 1f,
        MoonPhase.WaningGibbous or MoonPhase.WaxingGibbous => 0.75f,
        MoonPhase.LastQuarter or MoonPhase.FirstQuarter => 0.50f,
        MoonPhase.WaningCrescent or MoonPhase.WaxingCrescent => 0.25f,
        MoonPhase.NewMoon or _ => 0f,
    };

    private static float ComputeNightDepth(float hour)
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
