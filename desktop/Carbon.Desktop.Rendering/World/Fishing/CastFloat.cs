// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Fishing.Painters;

namespace Carbon.Desktop.Rendering.World.Fishing;

/// <summary>How the float moves through a cast: its flight, its bob and twitches, its going under and its way back.</summary>
internal static class CastFloat
{
    /// <summary>The seconds of one bob of a waiting float.</summary>
    public const float BobSeconds = 1.3f;

    private const float ArcBase = 18f;
    private const float ArcShare = 0.14f;
    private const float Dangle = 9f;
    private const float Drift = 12f;
    private const float FightDrag = 5f;
    private const int BiteUnder = 4;
    private const int SunkUnder = 7;

    /// <summary>Gets the float of a moment; <paramref name="tip"/> is where the rod's tip was just drawn.</summary>
    public static FloatPose Of(in CastScene scene, Vector2 tip, Vector2 fisher)
    {
        CastBeat beat = scene.Beat;
        Vector2 water = scene.Water;
        bool still = scene.Still;
        switch (beat.Moment)
        {
            case CastMoment.Throw:
                float flight = (beat.Age - CastStory.WindSeconds) / CastStory.FlightSeconds;
                // While the rod goes back the float is behind the fisher with it, out of sight.
                return flight <= 0f
                    ? default
                    : new FloatPose(Flight(tip, water, flight), 0, Shown: true, Afloat: false, Hook: false);
            case CastMoment.Wait:
                return Riding(water, still ? 0 : Bob(scene.Time));
            case CastMoment.Nibble:
                return Riding(water, Twitch(beat.Progress));
            case CastMoment.Bite:
                return Riding(water, BiteUnder + (still ? 0 : (int)MathF.Floor(beat.Age * 14f) % 2));
            case CastMoment.Fight:
                // The fish drags the float about under the surface.
                Vector2 drag = still ? Vector2.Zero : new Vector2(MathF.Sin(beat.Age * 3.1f) * FightDrag, MathF.Sin(beat.Age * 4.7f) * FightDrag * 0.4f);
                return Riding(water + drag, BiteUnder + (still ? 0 : (int)MathF.Floor(beat.Age * 9f) % 2));
            case CastMoment.Lift:
                return beat.Progress < CastStory.BreakShare ? Riding(water, BiteUnder) : default;
            case CastMoment.Empty:
            case CastMoment.CalledOff:
                float p = Smooth(beat.Progress);
                float hop = beat.Moment == CastMoment.Empty ? MathF.Sin(MathF.PI * p) * ArcBase : 0f;
                Vector2 back = Vector2.Lerp(water, tip + new Vector2(0f, Dangle), p) - new Vector2(0f, hop);
                return new FloatPose(back, 0, Shown: true, Afloat: p < 0.25f, Hook: beat.Moment == CastMoment.Empty);
            case CastMoment.Snap:
                Vector2 away = water - fisher;
                away = away.LengthSquared() > 1f ? Vector2.Normalize(away) : Vector2.UnitY;
                float sunk = Math.Clamp((beat.Progress - 0.3f) / 0.7f, 0f, 1f);
                int under = still ? 3 : (int)MathF.Round(sunk * SunkUnder);
                Vector2 drifted = water + (away * Drift * (still ? 0.5f : beat.Progress));
                return new FloatPose(drifted, under, under < FishingFloatPainter.Height - 1, Afloat: true, Hook: false);
            case CastMoment.None:
            case CastMoment.Hold:
            default:
                return default;
        }
    }

    /// <summary>Gets the point of the float <paramref name="p"/> (0 to 1) of the way from the tip to the water.</summary>
    public static Vector2 Flight(Vector2 tip, Vector2 water, float p)
    {
        p = Math.Clamp(p, 0f, 1f);
        float height = ArcBase + (Vector2.Distance(tip, water) * ArcShare);
        return Vector2.Lerp(tip, water, p) - new Vector2(0f, height * MathF.Sin(MathF.PI * p));
    }

    // One cell, every other half bob.
    private static int Bob(float time) => (int)MathF.Floor(time / (BobSeconds * 0.5f)) % 2 == 0 ? 0 : 1;

    // Down by one cell twice, up between.
    private static int Twitch(float progress) => progress is < 0.25f or (> 0.5f and < 0.75f) ? 1 : 0;

    private static float Smooth(float p) => p * p * (3f - (2f * p));

    private static FloatPose Riding(Vector2 water, int under) => new(water, under, Shown: true, Afloat: true, Hook: false);
}
