// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Attacks;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Combat.Attacks;

/// <summary>
/// A spell: the caster stands still and it goes off once. It is marked where the cast starts, circle or cone, and never
/// follows.
/// </summary>
internal sealed class SpellAttackRule(AttackStrikes strikes, BurningGround ground) : AttackKindRule
{
    public override float LeadSeconds(in AttackProfile profile, float distance, float secondsLeft) =>
        profile.Shape == AttackAreaShape.Cone
            ? MeleeAttackRule.SweepLeadSeconds(secondsLeft)
            : LeapAttackRule.LandingLeadSeconds(secondsLeft);

    public override AttackStateComponent Strike(
        WorldSimulation world,
        Entity attacker,
        in AttackStateComponent state,
        in AttackProfile profile,
        float deltaTime)
    {
        if (state.PhaseElapsedTicks != 1 || profile.AreaRadius <= 0f)
        {
            return state;
        }

        if (profile.Shape == AttackAreaShape.Cone)
        {
            return strikes.Arc(world, attacker, in state, world.Entities.GetTransform(attacker).Position, profile.AreaRadius, profile.HalfAngleRadians);
        }

        if (profile.LingerTicks > 0)
        {
            ground.Light(attacker, state.TargetPosition, state.Damage, state.TargetLayerMask, in profile);
        }

        return strikes.Circle(world, attacker, in state, state.TargetPosition, profile.AreaRadius);
    }
}
