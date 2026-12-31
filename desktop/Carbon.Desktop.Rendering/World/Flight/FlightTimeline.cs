// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.World.Flight.Backdrop;
using Carbon.Desktop.Rendering.World.Flight.Moments;

namespace Carbon.Desktop.Rendering.World.Flight;

/// <summary>
/// The time line of a flight, a pure function of the time left, the direction and the settings: it begins behind a closed
/// bank of clouds, plays, and ends with clouds that sweep past and open on the world.
/// </summary>
internal static class FlightTimeline
{
    public const float Duration = 2.15f;

    /// <summary>The seconds before the bank starts to part.</summary>
    public const float BankClosed = 0.10f;

    /// <summary>When the bank is gone.</summary>
    public const float BankOpen = 0.25f;

    /// <summary>When the closing clouds start to sweep: before it no frame shows the world.</summary>
    public const float SweepStart = Duration - 0.35f;

    private const float CaptionIn = 0.22f;
    private const float CaptionInSeconds = 0.18f;
    private const float CaptionOutSeconds = 0.13f;
    private const float Overshoot = 1.4f;

    public static FlightMoment At(float remainingSeconds, bool ascending, in FlightSettings settings)
    {
        float t = Math.Clamp(Duration - remainingSeconds, 0f, Duration);
        bool still = settings.ReduceMotion;
        float parted = Part(t, BankClosed, BankOpen);
        float end = Part(t, SweepStart, Duration);
        (float shown, float place) = Caption(t, still);
        CaptionMoment caption = new(shown, place);
        if (still)
        {
            return new FlightMoment(
                new BankMoment(0f, 1f - parted),
                new VesselMoment(0.48f, 0, 0, 0, 0),
                new LandMoment(ascending ? 0.45f : 1f, 0f, ascending ? 1f : 0f),
                0f,
                new EndMoment(0f, 1f - end),
                caption);
        }

        float height = ascending
            ? 0.72f - (0.38f * EaseInOut(Part(t, 0.40f, SweepStart)))
            : 0.30f + (0.36f * EaseInOut(Part(t, 0.05f, SweepStart)));

        // The sink before a climb, and the one cell the balloon settles by as it arrives.
        int dip = (ascending ? (int)MathF.Round(2f * MathF.Sin(MathF.PI * Part(t, 0.05f, 0.55f))) : 0) +
            (int)MathF.Round(Part(t, SweepStart - 0.2f, SweepStart));
        float rise = ascending ? 1f - EaseIn(Part(t, 0.30f, 1.90f)) : EaseOut(Part(t, 0.12f, 1.75f));
        float drop = ascending ? EaseOut(Part(t, 0.30f, 1.65f)) : 0f;
        float near = ascending ? 1f - EaseInOut(Part(t, 0.20f, 1.60f)) : EaseInOut(Part(t, 0.30f, 1.80f));
        return new FlightMoment(
            new BankMoment(EaseInOut(parted), parted < 1f ? 1f : 0f),
            new VesselMoment(height, dip, VesselSwing.Sway(t), VesselSwing.Lean(t), VesselSwing.Trail(t)),
            new LandMoment(rise, near, drop),
            Travel(t),
            new EndMoment(end, end < 1f ? 1f : 0f),
            caption);
    }

    // The way the air has made: at full pace, then ever slower over the last moments before the sweep.
    private static float Travel(float t)
    {
        const float Slowing = 0.35f;
        const float Lost = 0.75f;
        float from = SweepStart - Slowing;
        float into = Math.Clamp(t - from, 0f, Slowing);
        float after = Math.Max(0f, t - SweepStart);
        return MathF.Min(t, from) + into - (Lost * into * into / (2f * Slowing)) + (after * (1f - Lost));
    }

    // The caption enters with a little overshoot and leaves quickly, before the clouds sweep (docs/art/look.md rule 8).
    private static (float Shown, float Place) Caption(float t, bool still)
    {
        float arrive = Part(t, CaptionIn, CaptionIn + CaptionInSeconds);
        float leave = EaseIn(Part(t, SweepStart - CaptionOutSeconds, SweepStart));
        float back = arrive - 1f;
        float place = still ? 1f : (1f + ((Overshoot + 1f) * back * back * back) + (Overshoot * back * back)) * (1f - leave);
        return (MathF.Min(1f, arrive * 2f) * (1f - leave), place);
    }

    private static float Part(float t, float from, float to) => Math.Clamp((t - from) / (to - from), 0f, 1f);

    private static float EaseIn(float t) => t * t;

    private static float EaseOut(float t) => t * (2f - t);

    private static float EaseInOut(float t) => t * t * (3f - (2f * t));
}
