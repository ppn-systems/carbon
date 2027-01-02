// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.VectorArt.Compiled.Rigs;

namespace Carbon.App.Rendering.World.Props;

/// <summary>
/// Where a gone prop is a given time after its last blow: a tree cracks, topples in steps, lies and leaves; a bush is
/// pressed down; a rock stands for a moment. Pure: no state.
/// </summary>
/// <param name="Radians">Tilt magnitude about the foot.</param>
/// <param name="ScaleY">Height multiplier.</param>
/// <param name="Opacity">Alpha; 0 means there is nothing left to draw.</param>
internal readonly record struct PropFallPose(float Radians, float ScaleY, float Opacity)
{
    /// <summary>Pictures a second a falling tree is drawn at.</summary>
    public const float Pictures = 15f;

    /// <summary>Seconds one picture of the fall is shown.</summary>
    public const float PictureSeconds = 1f / Pictures;

    /// <summary>Seconds a tree cracks before it starts over.</summary>
    public const float CrackSeconds = CrackPictures * PictureSeconds;

    /// <summary>Pictures it topples in.</summary>
    public const int ToppleSteps = 7;

    private const int CrackPictures = 2;
    private const float ThudAt = 0.6f;
    private const float LieSeconds = 0.133f;
    private const float FadeSeconds = 0.134f;
    private const float CrackDegrees = 5f;
    private const float DownDegrees = 88f;
    private const float YoungShare = 2f / 3f;
    private const float PressSeconds = 0.08f;
    private const float PressedScaleY = 0.4f;
    private const float PressedGoneSeconds = 0.16f;
    private const float RockStandSeconds = 0.066f;
    private const float StillFadeSeconds = 0.2f;

    /// <summary>Gets when a tree of <paramref name="kind"/> meets the ground; 0 for what does not fall.</summary>
    public static float ThudSeconds(PropFallKind kind) => kind switch
    {
        PropFallKind.Tree => ThudAt,
        PropFallKind.YoungTree => ThudAt * YoungShare,
        PropFallKind.Pressed or PropFallKind.Rock or PropFallKind.Shatter or _ => 0f,
    };

    /// <summary>Gets when nothing of the prop is left.</summary>
    public static float EndSeconds(PropFallKind kind) => kind switch
    {
        PropFallKind.Tree => ThudAt + LieSeconds + FadeSeconds,
        PropFallKind.YoungTree => (ThudAt + LieSeconds + FadeSeconds) * YoungShare,
        PropFallKind.Pressed => PressedGoneSeconds,
        PropFallKind.Shatter => GreatRockShatter.Seconds,
        PropFallKind.Rock or _ => RockStandSeconds,
    };

    /// <summary>Samples the leaving of a prop of <paramref name="kind"/>.</summary>
    /// <param name="kind">How it leaves.</param>
    /// <param name="t">Seconds since the last blow.</param>
    /// <param name="reduceMotion">Keeps it standing and fades it at the end of its time.</param>
    public static PropFallPose Sample(PropFallKind kind, float t, bool reduceMotion)
    {
        // Still struck by nothing: the blade is on its way.
        if (t < 0f)
        {
            return new PropFallPose(0f, 1f, 1f);
        }

        float end = EndSeconds(kind);
        if (t >= end)
        {
            return new PropFallPose(0f, 1f, 0f);
        }

        if (reduceMotion)
        {
            float left = Math.Clamp((end - t) / StillFadeSeconds, 0f, 1f);
            return new PropFallPose(0f, 1f, left);
        }

        switch (kind)
        {
            case PropFallKind.Pressed:
                float press = Math.Clamp(t / PressSeconds, 0f, 1f);
                return new PropFallPose(0f, 1f - ((1f - PressedScaleY) * press), t < PressSeconds ? 1f : 0.5f);
            case PropFallKind.Rock:
            case PropFallKind.Shatter:
                return new PropFallPose(0f, 1f, 1f);
            case PropFallKind.Tree:
            case PropFallKind.YoungTree:
            default:
                float stretch = kind == PropFallKind.YoungTree ? YoungShare : 1f;
                return Topple((int)MathF.Floor(MathF.Floor(t * Pictures) / stretch), t / stretch);
        }
    }

    // The angle is that of the picture shown, one step each; the thud and the fade follow the true time.
    private static PropFallPose Topple(int picture, float t)
    {
        float degrees = CrackDegrees;
        if (t >= ThudAt)
        {
            degrees = DownDegrees;
        }
        else if (picture >= CrackPictures)
        {
            float step = KeyframeEasing.Apply(KeyframeEase.In, Math.Min(picture - CrackPictures + 1, ToppleSteps) / (float)ToppleSteps);
            degrees = CrackDegrees + ((DownDegrees - CrackDegrees) * step);
        }

        float leaving = t - ThudAt - LieSeconds;
        float opacity = leaving < 0f ? 1f : leaving < FadeSeconds * 0.5f ? 0.66f : 0.33f;
        return new PropFallPose(degrees * MathF.PI / 180f, 1f, opacity);
    }
}
