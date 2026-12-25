// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Simulation.ECS;

namespace Carbon.Combat.Attacks;

/// <summary>Where an attack is aimed: where its target will be when the blow arrives, as well as the attacker can tell.</summary>
internal static class AttackAim
{
    // A target slower than this is aimed at where it stands (speed squared, world units per second).
    private const float MovingSpeedSquared = 1f;

    /// <summary>Aims at <paramref name="target"/>; <see langword="false"/> when there is no such entity to aim at.</summary>
    /// <param name="entities">Where the target lives.</param>
    /// <param name="rule">The kind of the attack, which knows how long its blow takes to arrive.</param>
    /// <param name="profile">The attack.</param>
    /// <param name="target">Whom the attack is aimed at.</param>
    /// <param name="from">Where the attacker stands.</param>
    /// <param name="secondsLeft">Time left until the wind-up ends.</param>
    /// <param name="accuracy">Share of the lead the attacker takes.</param>
    /// <param name="aim">The point aimed at.</param>
    public static bool TryAim(
        EntityRegistry entities,
        AttackKindRule rule,
        in AttackProfile profile,
        Entity target,
        Vector2 from,
        float secondsLeft,
        float accuracy,
        out Vector2 aim)
    {
        if (!target.IsValid || !entities.IsAlive(target) || !entities.HasTransform(target))
        {
            aim = default;
            return false;
        }

        aim = entities.GetTransform(target).Position;
        if (entities.HasVelocity(target))
        {
            Vector2 velocity = entities.GetVelocity(target).Linear;
            if (velocity.LengthSquared() > MovingSpeedSquared)
            {
                float leadSeconds = rule.LeadSeconds(in profile, Vector2.Distance(from, aim), secondsLeft);
                aim += velocity * (leadSeconds * accuracy);
            }
        }

        return true;
    }
}
