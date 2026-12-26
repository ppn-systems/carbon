// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Combat.Attacks;

/// <summary>
/// A shot: it follows its target for most of its wind-up, then flies where it aimed, so that the line shown can be left.
/// </summary>
internal sealed class ProjectileAttackRule(IAttackEffects effects) : AttackKindRule
{
    private const uint FollowedTenthsOfWindup = 8U;
    private const float LeadPerSecondLeft = 0.5f;
    private const float MaxLeadSeconds = 0.55f;

    // A slow projectile is led as if it flew at least this fast.
    private const float MinLeadSpeed = 120f;
    private const int MaxProjectiles = 9;

    // A volley reaches to its outer shots, half the fan to each side; one shot flies on the aim itself.
    public override float HalfAngle(in AttackProfile profile) =>
        profile.ProjectileCount > 1 ? profile.SpreadDegrees * (MathF.PI / 360f) : 0f;

    public override bool Follows(in AttackProfile profile, uint windupTick) =>
        FollowsFor(in profile, windupTick, FollowedTenthsOfWindup);

    public override float LeadSeconds(in AttackProfile profile, float distance, float secondsLeft) =>
        MathF.Min(MaxLeadSeconds, (distance / MathF.Max(MinLeadSpeed, profile.ProjectileSpeed)) + (secondsLeft * LeadPerSecondLeft));

    public override AttackStateComponent Strike(
        WorldSimulation world,
        Entity attacker,
        in AttackStateComponent state,
        in AttackProfile profile,
        float deltaTime)
    {
        if (state.PhaseElapsedTicks != 1)
        {
            return state;
        }

        EntityRegistry entities = world.Entities;
        Vector2 pos = entities.GetTransform(attacker).Position;
        float attackerRadius = entities.HasCollider(attacker) ? entities.GetCollider(attacker).Radius : 0f;
        float stepDistance = MathF.Max(1e-3f, profile.ProjectileSpeed * MathF.Max(deltaTime, 1e-3f));
        uint lifetimeTicks = (uint)MathF.Ceiling(profile.MaxRange * 1.25f / stepDistance) + 1U;
        int count = Math.Clamp((int)profile.ProjectileCount, 1, MaxProjectiles);
        float baseAngle = MathF.Atan2(state.Direction.Y, state.Direction.X);
        float spreadRad = profile.SpreadDegrees * (MathF.PI / 180f);

        for (int p = 0; p < count; p++)
        {
            float t = count == 1 ? 0f : ((p / (float)(count - 1)) - 0.5f);
            float angle = baseAngle + (t * spreadRad);
            Vector2 dir = new(MathF.Cos(angle), MathF.Sin(angle));
            Vector2 spawn = pos + (dir * (attackerRadius + profile.ProjectileRadius + 1f));
            Vector2 velocity = dir * profile.ProjectileSpeed;
            uint flightTicks = (uint)MathF.Ceiling(Vector2.Distance(spawn, state.TargetPosition) / stepDistance);

            ProjectileLaunchRequest request = new(
                attacker,
                spawn,
                velocity,
                state.Damage,
                state.TargetLayerMask,
                lifetimeTicks,
                profile.ProjectileRadius,
                profile.ProjectileVisual);
            Entity projectile = effects.LaunchProjectile(world, in request);
            world.Events.Publish(new ProjectileLaunchedEvent(attacker, projectile, spawn, velocity, profile.ArcHeight, flightTicks));
        }

        return state;
    }
}
