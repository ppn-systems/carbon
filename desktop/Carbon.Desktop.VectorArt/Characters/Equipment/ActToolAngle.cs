// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Combat;

namespace Carbon.Desktop.VectorArt.Characters.Equipment;

/// <summary>
/// How the thing in the hand is turned during an act: a tool goes with the arm at its own wrist angle, a can or a bottle
/// stands and tips over. Item art points up and to the right.
/// </summary>
internal static class ActToolAngle
{
    private const float Degrees = MathF.PI / 180f;

    /// <summary>Gets the item art's rotation in radians.</summary>
    public static float Of(ActionAnimationKind kind, float progress, float armRadians, bool mirrorX, bool mends)
    {
        float side = mirrorX ? -1f : 1f;
        float tipping = MathF.Sin(Math.Clamp(progress, 0f, 1f) * MathF.PI);
        PlayerAct act = ActAnimations.ActOf(kind);
        if (act == PlayerAct.Pour)
        {
            return side * MathF.Min(1f, tipping * 1.6f) * 38f * Degrees;
        }

        if (act == PlayerAct.Drink)
        {
            return side * -tipping * 100f * Degrees;
        }

        if (act == PlayerAct.Sow)
        {
            return 0f;
        }

        // Cocked while the arm goes back, straight into the work at the contact, and back to carrying.
        (float cocked, float strike) = act switch
        {
            PlayerAct.Hammer => (-70f, -4f),
            PlayerAct.Till => (-55f, 12f),
            PlayerAct.Fell => (-30f, 4f),
            PlayerAct.Dig => (-10f, 4f),
            PlayerAct.None or PlayerAct.Swing or PlayerAct.Eat or PlayerAct.Drink or PlayerAct.Reach or PlayerAct.Sow
                or PlayerAct.Pour or PlayerAct.Pluck or PlayerAct.Kneel or _ => (-72f, -72f),
        };
        float contact = ActPicture.ContactFraction(kind, mends);
        float into = Math.Clamp((progress - (contact * 0.65f)) / MathF.Max(1e-3f, contact * 0.35f), 0f, 1f);
        float back = Math.Clamp((progress - 0.7f) / 0.3f, 0f, 1f);
        float wrist = float.Lerp(float.Lerp(cocked, strike, into), cocked, back);

        // The arm hangs down at rest; the tip leads it by the wrist.
        float tip = (MathF.PI * 0.5f) + armRadians + (wrist * Degrees);
        float world = mirrorX ? MathF.PI - tip : tip;
        return world + (MathF.PI * 0.25f);
    }
}
