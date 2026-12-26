// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.VectorArt.Animation.Poses;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>
/// How a struck monster is shoved back and squashed. Reduced motion takes both away; the flash and the flinch are drawn
/// elsewhere and stay.
/// </summary>
internal static class HurtRecoil
{
    /// <summary>Gets the shove and squash at this moment of a hit.</summary>
    /// <param name="hitFlashRemaining">Seconds left of the hit window.</param>
    /// <param name="amplitude">How strong this figure recoils.</param>
    /// <param name="facing">Where the figure faces; it is shoved the other way.</param>
    /// <param name="reduceMotion">Whether motion is reduced.</param>
    public static (Vector2 Offset, Vector2? Squash) Sample(float hitFlashRemaining, float amplitude, Vector2 facing, bool reduceMotion)
    {
        if (reduceMotion || hitFlashRemaining <= 0f)
        {
            return (Vector2.Zero, null);
        }

        // HitFlashRemaining counts down from the 0.16 s hit window set on the defender (HurtWindow.Seconds);
        // the 0.16–0.18 s recoil tail is under 0.02 world units, so it is cut rather than tracked on a second timer.
        float hitAge = HurtWindow.Seconds - hitFlashRemaining;
        (float distance, Vector2 scale) = MonsterHurtPose.Sample(hitAge, amplitude);
        Vector2 away = facing.LengthSquared() > 1e-4f ? -Vector2.Normalize(facing) : new Vector2(0f, -1f);
        return (away * distance, scale);
    }
}
