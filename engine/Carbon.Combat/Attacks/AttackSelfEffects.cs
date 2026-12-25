// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;

namespace Carbon.Combat.Attacks;

/// <summary>What an attack does for its own side as it goes off: the attacker heals, and helpers are asked for.</summary>
internal static class AttackSelfEffects
{
    /// <summary>Carries them out on the first active tick.</summary>
    public static void Apply(WorldSimulation world, Entity attacker, in AttackStateComponent state, in AttackProfile profile)
    {
        if (state.PhaseElapsedTicks != 1 || (profile.SelfHealFraction <= 0f && profile.SummonCount == 0))
        {
            return;
        }

        EntityRegistry entities = world.Entities;
        if (profile.SelfHealFraction > 0f && entities.HasHealth(attacker))
        {
            HealthComponent hp = entities.GetHealth(attacker);
            entities.SetHealth(attacker, HealthMath.Heal(in hp, hp.Max * profile.SelfHealFraction));
            world.MarkDirty(attacker, EntityDirtyMask.Health);
        }

        world.Events.Publish(new AttackUtilityEvent(attacker, state.ProfileId, profile.SelfHealFraction, profile.SummonCount));
    }
}
