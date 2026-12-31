// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Compiled.Rigs;
using Carbon.Desktop.VectorArt.Rendering;

namespace Carbon.Desktop.Rendering.World.Fishing;

/// <summary>Where the rod points and how it bends in each moment of a cast: over the water and clear of the face.</summary>
internal static class CastPoser
{
    public const string HoldClip = "fish";
    public const string HoldSideClip = "fish_side";
    public const string ShowClip = "fish_hold";

    /// <summary>How far a bite drops the tip, in degrees.</summary>
    public const float BiteDip = 12f;

    private const float Degrees = MathF.PI / 180f;
    private const float Back = -124f;
    private const float Lifted = -48f;
    private const float WhipSeconds = 0.22f;
    private const float Overshoot = 18f;
    private const float HandHeight = 16f;

    /// <summary>Gets the pose of one moment.</summary>
    public static CastPose Of(in CastScene scene, Vector2 fisher)
    {
        if (!scene.Shows)
        {
            return CastPose.Free;
        }

        CastBeat beat = scene.Beat;
        if (beat.Moment == CastMoment.Hold)
        {
            return new CastPose(ShowClip, 0f, 0, ShowsRod: false);
        }

        RigView view = RigPoser.ViewOf(scene.Facing);
        // Side on the float lies ahead; from the front it lies below, from behind above.
        float held = view switch
        {
            RigView.Side => -34f,
            RigView.Back => -56f,
            RigView.Front or _ => -18f,
        };
        float tip = held;
        float bent = 0f;
        switch (beat.Moment)
        {
            case CastMoment.Throw:
                tip = Whip(beat.Age, held);
                break;
            case CastMoment.Bite:
                tip = held + BiteDip;
                bent = beat.Progress;
                break;
            case CastMoment.Fight:
                // The rod is dragged down and eased again as the fish pulls; harder while it is off the zone.
                float drag = scene.Still ? 0f : MathF.Sin(beat.Age * (scene.Slipping ? 17f : 8f)) * (scene.Slipping ? 7f : 4f);
                tip = held + BiteDip + drag;
                bent = 1f;
                break;
            case CastMoment.Lift:
                float free = Math.Clamp((beat.Progress - CastStory.BreakShare) / (1f - CastStory.BreakShare), 0f, 1f);
                tip = float.Lerp(held + BiteDip, view == RigView.Front ? -20f : Lifted, free);
                bent = 1f - (free * 0.75f);
                break;
            case CastMoment.Snap when !scene.Still:
                // The rod springs straight and past it, then comes to rest.
                float swing = MathF.Cos(beat.Age * 20f) * MathF.Exp(-beat.Age * 6f);
                tip = held - (16f * MathF.Exp(-beat.Age * 4f) * MathF.Cos(beat.Age * 14f)) + (BiteDip * MathF.Exp(-beat.Age * 30f));
                bent = swing;
                break;
            case CastMoment.None:
            case CastMoment.Wait:
            case CastMoment.Nibble:
            case CastMoment.Hold:
            case CastMoment.Empty:
            case CastMoment.CalledOff:
            case CastMoment.Snap:
            default:
                break;
        }

        float angle = (VectorRigRenderer.IsMirrored(scene.Facing) ? 180f - tip : tip) * Degrees;
        (float sin, float cos) = MathF.SinCos(angle);
        Vector2 pull = scene.Water - (fisher - new Vector2(0f, HandHeight));
        int side = (cos * pull.Y) - (sin * pull.X) >= 0f ? 1 : -1;
        int bend = side * (int)MathF.Round(bent * BentRod.Steps);
        string clip = view == RigView.Side ? HoldSideClip : HoldClip;
        return new CastPose(clip, angle, bend, ShowsRod: true);
    }

    // Back over the shoulder, then forward past the held angle and back to it.
    private static float Whip(float age, float held)
    {
        if (age < CastStory.WindSeconds)
        {
            float wind = age / CastStory.WindSeconds;
            return float.Lerp(held, Back, wind * (2f - wind));
        }

        float p = Math.Min(1f, (age - CastStory.WindSeconds) / WhipSeconds);
        float over = p > 0.5f ? MathF.Sin(MathF.PI * ((p - 0.5f) / 0.5f)) * Overshoot : 0f;
        return float.Lerp(Back, held, Math.Min(1f, p * 2f)) + over;
    }
}
