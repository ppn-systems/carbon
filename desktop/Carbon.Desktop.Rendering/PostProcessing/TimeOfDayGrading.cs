// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Desktop.Rendering.PostProcessing;

/// <summary>
/// Time-of-day colour grading curves (ADR-041, <c>docs/art/graphics-quality.md</c>): a muted, moody
/// noon; subdued golden hours; a violet dusk; and a cool, desaturated night with blue shadows (the eye loses colour
/// first in the dark), so lit pools of torchlight read as the only warm colour. Rain greys and cools every grade.
/// </summary>
public static class TimeOfDayGrading
{
    private static readonly ColorGrade s_night = new(new Vector3(0.012f, 0.020f, 0.055f), new Vector3(0.88f, 0.95f, 1.08f), 1.08f, 0.66f, 0.55f);
    private static readonly ColorGrade s_newMoon = new(new Vector3(0.004f, 0.006f, 0.014f), new Vector3(0.84f, 0.88f, 0.96f), 1.14f, 0.65f, 0.80f);
    private static readonly ColorGrade s_bloodMoon = new(new Vector3(0.045f, 0.005f, 0.008f), new Vector3(1.16f, 0.72f, 0.74f), 1.15f, 0.92f, 0.64f);
    private static readonly ColorGrade s_bloodWarning = new(new Vector3(0.038f, 0.010f, 0.016f), new Vector3(1.12f, 0.80f, 0.74f), 1.06f, 1.06f, 0.38f);
    private static readonly ColorGrade s_dawn = new(new Vector3(0.028f, 0.018f, 0.040f), new Vector3(1.02f, 0.93f, 0.92f), 1.06f, 0.80f, 0.40f);
    private static readonly ColorGrade s_morning = new(new Vector3(0.012f, 0.010f, 0.016f), new Vector3(0.99f, 0.98f, 0.96f), 1.08f, 0.86f, 0.32f);
    private static readonly ColorGrade s_noon = new(new Vector3(0.004f, 0.008f, 0.016f), new Vector3(0.97f, 0.98f, 0.98f), 1.10f, 0.88f, 0.30f);
    private static readonly ColorGrade s_golden = new(new Vector3(0.030f, 0.012f, 0.004f), new Vector3(1.04f, 0.94f, 0.82f), 1.10f, 0.96f, 0.36f);
    private static readonly ColorGrade s_dusk = new(new Vector3(0.030f, 0.014f, 0.055f), new Vector3(0.99f, 0.90f, 0.98f), 1.10f, 0.84f, 0.42f);

    /// <summary>Gets the one grade under the ground whatever the hour: a cool shade, muted, closed in at the edges.</summary>
    public static ColorGrade Underground { get; } =
        new(new Vector3(0.010f, 0.012f, 0.038f), new Vector3(0.94f, 0.97f, 1.06f), 1.08f, 0.85f, 0.45f);

    // Wide twilight keyframes so dusk/dawn transitions evolve slowly without abrupt shifts (ADR-068).
    private static readonly (float Hour, ColorGrade Grade)[] s_keys =
    [
        (0f, s_night),
        (4.0f, s_night),
        (5.8f, s_dawn),
        (7.8f, s_morning),
        (12.0f, s_noon),
        (15.8f, s_morning),
        (17.5f, s_golden),
        (19.2f, s_dusk),
        (21.5f, s_night),
        (24f, s_night),
    ];

    private static readonly ColorGrade s_rain = new(new Vector3(0.020f, 0.025f, 0.035f), new Vector3(0.94f, 0.97f, 1.02f), 0.96f, 0.80f, 0.30f);

    /// <summary>Gets the grade for an hour of day and a rain intensity.</summary>
    /// <param name="hour">Hour of day, any value (wrapped to 0..24).</param>
    /// <param name="rain">Rain intensity, 0..1.</param>
    /// <returns>The grade.</returns>
    internal static ColorGrade Sample(float hour, float rain) =>
        Sample(hour, rain, moonIllumination: 1f, bloodMoon: 0f, bloodWarning: 0f);

    /// <summary>Gets the grade of a frame: the one grade under the ground, or that of the hour above it.</summary>
    public static ColorGrade For(bool underground, float hour, float rain, float moonIllumination, float bloodMoon, float bloodWarning) =>
        underground ? Underground : Sample(hour, rain, moonIllumination, bloodMoon, bloodWarning);

    /// <summary>Gets the grade for an hour of day, rain intensity, lunar illumination, and Blood Moon strength (ADR-068).</summary>
    public static ColorGrade Sample(float hour, float rain, float moonIllumination, float bloodMoon, float bloodWarning = 0f)
    {
        float h = ((hour % 24f) + 24f) % 24f;
        ColorGrade grade = s_keys[^1].Grade;
        for (int i = 0; i + 1 < s_keys.Length; i++)
        {
            (float h0, ColorGrade g0) = s_keys[i];
            (float h1, ColorGrade g1) = s_keys[i + 1];
            if (h >= h0 && h <= h1)
            {
                float t = (h - h0) / (h1 - h0);
                float smooth = t * t * (3f - (2f * t));
                grade = ColorGrade.Lerp(in g0, in g1, (0.55f * t) + (0.45f * smooth));
                break;
            }
        }

        float nightWeight = NightWeight(h);
        if (nightWeight > 0.001f)
        {
            float darkMix = Math.Clamp(1f - moonIllumination, 0f, 1f) * nightWeight;
            if (darkMix > 0.001f)
            {
                grade = ColorGrade.Lerp(in grade, in s_newMoon, darkMix);
            }

            float bloodMix = Math.Clamp(bloodMoon, 0f, 1f) * nightWeight;
            if (bloodMix > 0.001f)
            {
                grade = ColorGrade.Lerp(in grade, in s_bloodMoon, bloodMix);
            }
        }

        if (bloodWarning > 0.001f)
        {
            grade = ColorGrade.Lerp(in grade, in s_bloodWarning, Math.Clamp(bloodWarning, 0f, 1f) * 0.65f);
        }

        float wet = Math.Clamp(rain, 0f, 1f) * 0.7f;
        if (wet <= 0f)
        {
            return grade;
        }

        // Rain multiplies the gain and saturation down rather than replacing the hour's grade, so night stays night.
        ColorGrade wetGrade = grade with
        {
            Lift = Vector3.Lerp(grade.Lift, s_rain.Lift, wet),
            Gain = grade.Gain * Vector3.Lerp(Vector3.One, s_rain.Gain, wet),
            Contrast = grade.Contrast * (1f + ((s_rain.Contrast - 1f) * wet)),
            Saturation = grade.Saturation * (1f + ((s_rain.Saturation - 1f) * wet)),
            Vignette = MathF.Max(grade.Vignette, s_rain.Vignette * wet),
        };
        return wetGrade;
    }

    private static float NightWeight(float h)
    {
        if (h < 4.0f || h >= 21.5f)
        {
            return 1f;
        }

        if (h < 7.0f)
        {
            float t = (h - 4.0f) / 3.0f;
            return 1f - (t * t * (3f - (2f * t)));
        }

        if (h < 17.5f)
        {
            return 0f;
        }

        float d = (h - 17.5f) / 4.0f;
        return d * d * (3f - (2f * d));
    }
}
