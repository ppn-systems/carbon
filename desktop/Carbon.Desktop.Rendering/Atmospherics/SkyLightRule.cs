// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Maps.Environment;
using Carbon.Maps.Caverns.Kinds;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>The rule of the light (ADR-068): what the sky gives under given conditions, with its colours and keyframes.</summary>
internal static class SkyLightRule
{
    private const float ThunderNightFloor = 0.4f;

    private static readonly Vector3 s_newMoonAmbient = new(0.055f, 0.065f, 0.115f);
    private static readonly Vector3 s_dungeonAmbient = new(0.115f, 0.133f, 0.2f);
    private static readonly Vector3 s_frostAmbient = new(0.15f, 0.23f, 0.33f);
    private static readonly Vector3 s_sandAmbient = new(0.22f, 0.17f, 0.125f);
    private static readonly Vector3 s_bogAmbient = new(0.12f, 0.205f, 0.145f);
    private static readonly Vector3 s_emberAmbient = new(0.235f, 0.118f, 0.11f);
    private static readonly Vector3 s_arenaAmbient = new(0.17f, 0.19f, 0.28f);
    private static readonly Vector3 s_nightVisionDungeonAmbient = new(0.58f, 0.62f, 0.70f);
    private static readonly Vector3 s_fullMoonAmbient = new(0.26f, 0.31f, 0.48f);
    private static readonly Vector3 s_bloodMoonAmbient = new(0.27f, 0.08f, 0.10f);
    private static readonly Vector3 s_bloodWarningTint = new(1.12f, 0.72f, 0.68f);
    private static readonly Vector3 s_overcastTint = new(0.9f, 0.95f, 1.05f);
    private static readonly Vector3 s_flashLight = new(1.1f, 1.15f, 1.25f);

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

    /// <summary>Gets the light night vision never lets the overworld fall below, under water too.</summary>
    public static Vector3 NightVisionFloor { get; } = new(0.52f, 0.52f, 0.52f);

    /// <summary>Gets the light the conditions ask for.</summary>
    public static SkyLight For(in SkyConditions sky)
    {
        // Under the ground there is no sky: perpetual darkness (ADR-076).
        if (sky.Kind == WorldKind.Dungeon)
        {
            Vector3 dark = sky.NightVision ? s_nightVisionDungeonAmbient : (sky.Arena ? s_arenaAmbient : MineAir(sky.Mine));
            return new SkyLight(dark, dark, 1f, 0f, 0f, 0f, 0f, 0f);
        }

        float nightDepth = NightDepthAt(sky.Hour);
        float moonBase = MoonBrightness(sky.Moon);
        float effectiveMoon = Math.Clamp(moonBase * (1f - (0.65f * sky.Rain)), 0f, 1f);
        bool bloody = sky.NightEvent == NightEventKind.BloodMoon;
        float blood = bloody && sky.NightEventPhase == NightEventPhase.Active ? 1f : 0f;
        float warning = bloody && sky.NightEventPhase == NightEventPhase.Warning ? 1f : 0f;

        // The night is told apart from the weather: what lamps and sounds go by is the hour's light under a clear sky.
        Vector3 clear = HourLight(sky.Hour, moonBase, nightDepth, blood, warning);
        if (sky.NightVision)
        {
            clear = Vector3.Max(clear, NightVisionFloor);
        }

        Vector3 light = HourLight(sky.Hour, effectiveMoon, nightDepth, blood, warning);
        light *= 1f - (0.28f * sky.Rain);                                      // overcast
        light = Vector3.Lerp(light, light * s_overcastTint, sky.Rain);         // cooler
        if (sky.Thunder)
        {
            light *= 0.85f;
        }

        if (sky.Flash > 0.01f)
        {
            light = Vector3.Lerp(light, s_flashLight, Math.Clamp(sky.Flash * 0.65f, 0f, 1f));
        }

        if (sky.NightVision)
        {
            light = Vector3.Max(light, NightVisionFloor);
        }

        return new SkyLight(light, clear, nightDepth, effectiveMoon, blood, warning, sky.Rain, sky.Thunder ? 1f : 0f);
    }

    /// <summary>Gets how far into the night an hour is: 0 by day, 1 from late evening to before dawn.</summary>
    public static float NightDepthAt(float hour)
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

    /// <summary>Gets how much light a moon of this phase gives, 0..1.</summary>
    public static float MoonBrightness(MoonPhase phase) => phase switch
    {
        MoonPhase.FullMoon => 1f,
        MoonPhase.WaningGibbous or MoonPhase.WaxingGibbous => 0.75f,
        MoonPhase.LastQuarter or MoonPhase.FirstQuarter => 0.50f,
        MoonPhase.WaningCrescent or MoonPhase.WaxingCrescent => 0.25f,
        MoonPhase.NewMoon or _ => 0f,
    };

    /// <summary>Gets how dark a light is: 0 in full light, 1 once it is as weak as deep night.</summary>
    public static float DarknessOf(Vector3 light) =>
        Math.Clamp((0.80f - ((light.X * 0.3f) + (light.Y * 0.55f) + (light.Z * 0.15f))) / 0.45f, 0f, 1f);

    /// <summary>Gets how much of a night it is by the light under a clear sky and the thunderstorm.</summary>
    public static float NightOf(Vector3 clearAmbient, float thunder) =>
        MathF.Max(DarknessOf(clearAmbient), ThunderNightFloor * thunder);

    /// <summary>Gets the darkness of the night by its depth, the moon and a Blood Moon.</summary>
    public static float NightDarkness(float nightDepth, float moon, float bloodMoon)
    {
        float moonDarkness = nightDepth * (1f - (moon * 0.72f));
        float bloodDarkness = nightDepth * 0.55f * bloodMoon;
        return Math.Clamp(MathF.Max(moonDarkness, bloodDarkness), 0f, 1f);
    }

    // The ambient light of the hour under the given moon, before rain, thunder and lightning darken or brighten it.
    private static Vector3 HourLight(float hour, float moon, float nightDepth, float blood, float warning)
    {
        Vector3 lunarNight = Vector3.Lerp(s_newMoonAmbient, s_fullMoonAmbient, moon);
        if (blood > 0f)
        {
            lunarNight = Vector3.Lerp(lunarNight, s_bloodMoonAmbient, blood);
        }

        Vector3 light = Vector3.Lerp(SampleAmbient(hour), lunarNight, nightDepth);
        if (warning > 0f)
        {
            float duskWeight = Math.Clamp(1f - (MathF.Abs(hour - 18f) / 1.5f), 0.25f, 1f);
            light = Vector3.Lerp(light, light * s_bloodWarningTint, warning * duskWeight);
        }

        return light;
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

    // The dark of a mine leans to the colour of its rock; a stone mine keeps the cave's cold blue.
    private static Vector3 MineAir(MineKind mine) => mine switch
    {
        MineKind.Frost => s_frostAmbient,
        MineKind.Sand => s_sandAmbient,
        MineKind.Bog => s_bogAmbient,
        MineKind.Ember => s_emberAmbient,
        MineKind.Stone or _ => s_dungeonAmbient,
    };
}
