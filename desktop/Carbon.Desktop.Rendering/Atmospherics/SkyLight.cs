// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>The light of the sky as one value: what <see cref="SkyLightRule"/> wants, and what is shown on the way there.</summary>
/// <param name="Ambient">The ambient light multiplier, under the weather.</param>
/// <param name="ClearAmbient">The light of the hour under a clear sky, which the night is told by.</param>
/// <param name="NightDepth">How far into the night it is, 0 by day and 1 at midnight, whatever the moon.</param>
/// <param name="Moon">The moon's illumination after cloud cover, 0..1.</param>
/// <param name="BloodMoon">The strength of an active Blood Moon, 0..1.</param>
/// <param name="BloodWarning">The strength of the Blood Moon's dusk warning, 0..1.</param>
/// <param name="Rain">How hard it rains, 0..1.</param>
/// <param name="Thunder">The strength of the thunderstorm, 0..1.</param>
internal readonly record struct SkyLight(
    Vector3 Ambient,
    Vector3 ClearAmbient,
    float NightDepth,
    float Moon,
    float BloodMoon,
    float BloodWarning,
    float Rain,
    float Thunder)
{
    private const float BlendRate = 1.6f;
    private const float LongestStep = 0.25f;

    // How much of the way the ambient light goes in one step at least while lightning flashes, so the crack is not damped away.
    private const float FlashRise = 0.55f;
    private const float FlashSeen = 0.05f;

    /// <summary>Gets the light of a clear bright day, which the sky starts from.</summary>
    public static SkyLight Day => new(Vector3.One, Vector3.One, 0f, 1f, 0f, 0f, 0f, 0f);

    /// <summary>
    /// Gets how dark the hour is: 0 at noon, 1 at midnight. It follows the hour, the moon and night vision, not the rain or
    /// the lightning, and a thunderstorm only raises it to a dim 0.4.
    /// </summary>
    public float Night => SkyLightRule.NightOf(this.ClearAmbient, this.Thunder);

    /// <summary>Gets normalized nocturnal darkness (0 = bright day, 1 = moonless black night).</summary>
    public float Darkness => SkyLightRule.NightDarkness(this.NightDepth, this.Moon, this.BloodMoon);

    /// <summary>Gets the light one frame of <paramref name="dt"/> seconds nearer <paramref name="wanted"/>.</summary>
    /// <param name="wanted">The light the rule asks for.</param>
    /// <param name="dt">Frame time in seconds.</param>
    /// <param name="flash">The thunderstorm's flash, as it strikes.</param>
    public SkyLight Toward(in SkyLight wanted, float dt, float flash)
    {
        float alpha = 1f - MathF.Exp(-BlendRate * Math.Clamp(dt, 0f, LongestStep));
        return new SkyLight(
            Vector3.Lerp(this.Ambient, wanted.Ambient, flash > FlashSeen ? MathF.Max(alpha, FlashRise) : alpha),
            Vector3.Lerp(this.ClearAmbient, wanted.ClearAmbient, alpha),
            this.NightDepth + ((wanted.NightDepth - this.NightDepth) * alpha),
            this.Moon + ((wanted.Moon - this.Moon) * alpha),
            this.BloodMoon + ((wanted.BloodMoon - this.BloodMoon) * alpha),
            this.BloodWarning + ((wanted.BloodWarning - this.BloodWarning) * alpha),
            this.Rain + ((wanted.Rain - this.Rain) * alpha),
            this.Thunder + ((wanted.Thunder - this.Thunder) * alpha));
    }
}
