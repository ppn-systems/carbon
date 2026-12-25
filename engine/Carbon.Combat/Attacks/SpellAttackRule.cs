// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Combat.Attacks;

/// <summary>
/// A spell: the caster stands still and it goes off once. A cone is aimed like a blow; a ground circle is marked where the
/// cast starts and stays there.
/// </summary>
internal sealed class SpellAttackRule(AttackStrikes strikes) : AttackKindRule
{
    public override bool Follows(in AttackProfile profile, uint windupTick) =>
        profile.Shape == AttackAreaShape.Cone && MeleeAttackRule.SweepFollows(in profile, windupTick);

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

        return profile.Shape == AttackAreaShape.Cone
            ? strikes.Arc(world, attacker, in state, world.Entities.GetTransform(attacker).Position, profile.AreaRadius, profile.HalfAngleRadians)
            : strikes.Circle(world, attacker, in state, state.TargetPosition, profile.AreaRadius);
    }
}
