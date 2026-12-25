// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Combat.Attacks;

/// <summary>A blow: it creeps and turns towards its target early in the wind-up, lunges, and sweeps an arc.</summary>
internal sealed class MeleeAttackRule(AttackStrikes strikes) : AttackKindRule
{
    // A sweep turns with its target for this many tenths of its wind-up, then holds so that it can be dodged.
    private const uint FollowedTenthsOfWindup = 6U;
    private const float LungeCreepSpeed = 50f;
    private const float LeadPerSecondLeft = 0.55f;
    private const float MaxLeadSeconds = 0.25f;

    /// <summary>Gets whether a swept arc (a blow or a cone) still turns with its target.</summary>
    public static bool SweepFollows(in AttackProfile profile, uint windupTick) =>
        profile.WindupTicks <= 1U || windupTick * 10U <= profile.WindupTicks * FollowedTenthsOfWindup;

    /// <summary>Gets the lead of a swept arc (a blow or a cone).</summary>
    public static float SweepLeadSeconds(float secondsLeft) => MathF.Min(MaxLeadSeconds, secondsLeft * LeadPerSecondLeft);

    public override bool Follows(in AttackProfile profile, uint windupTick) => SweepFollows(in profile, windupTick);

    public override float LeadSeconds(in AttackProfile profile, float distance, float secondsLeft) => SweepLeadSeconds(secondsLeft);

    public override Vector2 WindupVelocity(in AttackStateComponent state, in AttackProfile profile) =>
        profile.LungeDistance > 0f ? state.Direction * LungeCreepSpeed : Vector2.Zero;

    public override Vector2 TravelVelocity(in AttackStateComponent state, in AttackProfile profile, float seconds) =>
        state.Direction * (profile.LungeDistance / seconds);

    public override AttackAreaShape AreaShape(in AttackProfile profile) => AttackAreaShape.Cone;

    // Every active tick sweeps; the hit list keeps a target from being struck twice.
    public override AttackStateComponent Strike(
        WorldSimulation world,
        Entity attacker,
        in AttackStateComponent state,
        in AttackProfile profile,
        float deltaTime) =>
        strikes.Arc(world, attacker, in state, world.Entities.GetTransform(attacker).Position, profile.AreaRadius, profile.HalfAngleRadians);
}
