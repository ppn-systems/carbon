// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Combat.Attacks;

/// <summary>A leap: the landing point is marked when it starts, the attacker flies there and strikes around itself.</summary>
internal sealed class LeapAttackRule(AttackStrikes strikes) : AttackKindRule
{
    private const float LeadPerSecondLeft = 0.70f;
    private const float MaxLeadSeconds = 0.55f;

    /// <summary>Gets the lead of a mark on the ground (a landing point or a spell's circle).</summary>
    public static float LandingLeadSeconds(float secondsLeft) => MathF.Min(MaxLeadSeconds, secondsLeft * LeadPerSecondLeft);

    public override float LeadSeconds(in AttackProfile profile, float distance, float secondsLeft) => LandingLeadSeconds(secondsLeft);

    public override Vector2 TravelVelocity(in AttackStateComponent state, in AttackProfile profile, float seconds) =>
        (state.TargetPosition - state.Origin) / seconds;

    public override AttackAreaShape AreaShape(in AttackProfile profile) => AttackAreaShape.Circle;

    public override AttackStateComponent Strike(
        WorldSimulation world,
        Entity attacker,
        in AttackStateComponent state,
        in AttackProfile profile,
        float deltaTime) =>
        state.PhaseElapsedTicks == 1
            ? strikes.Circle(world, attacker, in state, world.Entities.GetTransform(attacker).Position, profile.AreaRadius)
            : state;
}
