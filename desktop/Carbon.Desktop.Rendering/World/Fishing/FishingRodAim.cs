// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.VectorArt.Characters;

namespace Carbon.Desktop.Rendering.World.Fishing;

/// <summary>Where the tip of a rod with a line out points, as a screen angle: up and toward the float, clear of the face.</summary>
internal static class FishingRodAim
{
    /// <summary>How far a bite bends the tip down.</summary>
    public const float BiteBend = 12f;

    private const float Degrees = MathF.PI / 180f;
    private const float Back = -124f;
    private const float Lift = -48f;

    /// <summary>Gets the angle for one moment of a cast.</summary>
    /// <param name="view">The view the fisher shows.</param>
    /// <param name="west">Whether they face west.</param>
    /// <param name="castAge">Seconds since the line went out.</param>
    /// <param name="bite">Whether a fish has the hook.</param>
    /// <param name="catching">Whether the fish is on its way in.</param>
    /// <param name="still">Whether motion is reduced.</param>
    public static float Of(RigView view, bool west, float castAge, bool bite, bool catching, bool still)
    {
        // Side on the float lies ahead; seen along the rod's way it stays to one side of the head.
        float held = view switch
        {
            RigView.Side => -36f,
            RigView.Back => -52f,
            RigView.Front or _ => -30f,
        };
        float tip = catching ? Lift : held;
        if (!still && castAge >= 0f && castAge < FishingFloat.FlightSeconds)
        {
            // The whip: from behind the shoulder, past the held angle and back to it.
            float p = castAge / FishingFloat.FlightSeconds;
            tip = float.Lerp(Back, held, Math.Min(1f, p * 1.8f)) + (MathF.Sin(MathF.PI * Math.Max(0f, (p * 1.8f) - 1f) / 0.8f) * 18f);
        }

        if (bite)
        {
            tip += BiteBend;
        }

        return (west ? 180f - tip : tip) * Degrees;
    }
}
