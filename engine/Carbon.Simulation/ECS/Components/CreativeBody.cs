// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Simulation.ECS.Systems;

namespace Carbon.Simulation.ECS.Components;

/// <summary>How the body of a player who flies in Creative Mode differs from a walking one (ADR-078).</summary>
public static class CreativeBody
{
    /// <summary>
    /// Gets the collider for flying, which passes everything, or for walking again, which is solid and swims.
    /// </summary>
    /// <param name="current">The player's collider; its mask is replaced.</param>
    /// <param name="flying">Whether the player flies.</param>
    public static Collider2D ColliderFor(Collider2D current, bool flying)
    {
        Collider2D solid = current with { Mask = uint.MaxValue };
        return flying ? CreativeColliders.AsNoClip(solid) : SwimmingColliders.AsSwimmer(solid);
    }

    /// <summary>
    /// Sets the height of the jump: a flyer holds <see cref="CreativeColliders.FlightVisualHeight"/> and no arc, and one who
    /// walks again comes down to the ground unless in a jump.
    /// </summary>
    /// <param name="jump">The player's jump.</param>
    /// <param name="flying">Whether the player flies.</param>
    /// <returns>Whether <paramref name="jump"/> changed.</returns>
    public static bool TryAdjustJump(ref JumpComponent jump, bool flying)
    {
        if (!flying)
        {
            if (jump.IsAirborne || (jump.VisualHeight == 0f && jump.PreviousVisualHeight == 0f))
            {
                return false;
            }

            jump.PreviousVisualHeight = jump.VisualHeight;
            jump.VisualHeight = 0f;
            return true;
        }

        if (!jump.IsAirborne &&
            MathF.Abs(jump.VisualHeight - CreativeColliders.FlightVisualHeight) < 0.01f &&
            MathF.Abs(jump.PreviousVisualHeight - CreativeColliders.FlightVisualHeight) < 0.01f)
        {
            return false;
        }

        float height = jump.IsAirborne && jump.DurationSeconds > 0f
            ? JumpSystem.EvaluateArcHeight(jump.ElapsedSeconds / jump.DurationSeconds, jump.PeakHeight)
            : jump.VisualHeight;
        jump.ElapsedSeconds = 0f;
        jump.PreviousElapsedSeconds = 0f;
        jump.DurationSeconds = 0f;
        jump.CooldownRemaining = 0f;
        jump.PreviousVisualHeight = MathF.Max(0f, height);
        jump.VisualHeight = CreativeColliders.FlightVisualHeight;
        return true;
    }
}
