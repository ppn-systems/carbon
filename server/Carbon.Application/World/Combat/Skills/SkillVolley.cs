// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Players;
using Carbon.Application.World.Projectiles;
using Carbon.Primitives.Time;
using Carbon.Progression.Characters;
using Carbon.Progression.Skills;

namespace Carbon.Application.World.Combat.Skills;

/// <summary>The arrows of a volley, fanned around the aim; each rolls its own critical hit, in the order they leave.</summary>
internal sealed class SkillVolley(ProjectileService projectiles, CriticalRolls criticals, int tickRate)
{
    private readonly ProjectileService _projectiles = projectiles ?? throw new ArgumentNullException(nameof(projectiles));
    private readonly CriticalRolls _criticals = criticals ?? throw new ArgumentNullException(nameof(criticals));

    public void Fire(PlayerState state, SkillDefinition skill, in SkillSpec spec, in SkillShot shot, float damage, float critBonus)
    {
        int count = Math.Clamp((int)spec.ProjectileCount, 1, 9);
        float spread = skill.HalfAngleRad * 2f;
        float baseAngle = MathF.Atan2(shot.Direction.Y, shot.Direction.X);
        float speed = skill.ProjectileSpeed > 0f ? skill.ProjectileSpeed : 390f;
        float range = spec.CastRange > 0f ? spec.CastRange : 240f;
        uint lifeTicks = (uint)Math.Max(12, SimulationTicks.RoundedUp(range / speed, tickRate));
        ushort visual = skill.ProjectileVisual > 0 ? skill.ProjectileVisual : (ushort)3;
        ShotAffliction affliction = string.IsNullOrEmpty(skill.ProcEffectKey)
            ? default
            : new ShotAffliction(skill.ProcEffectKey, skill.ProcChanceAt(in spec), spec.ProcLevel, skill.Id);

        for (int i = 0; i < count; i++)
        {
            float share = count == 1 ? 0f : ((i / (float)(count - 1)) - 0.5f);
            float angle = baseAngle + (share * spread);
            Vector2 direction = new(MathF.Cos(angle), MathF.Sin(angle));
            bool critical = _criticals.Roll(state, critBonus);
            _ = _projectiles.Spawn(
                shot.Origin + (direction * 10f),
                new ProjectileState(
                    Entity: default,
                    OwnerNetworkId: state.Session.PlayerNetworkId,
                    OwnerConnectionId: state.Session.ConnectionId,
                    FromPlayer: true,
                    VisualArchetype: visual,
                    Damage: CombatRoll.ApplyCritical(damage, critical, state.Stats.CritDamage),
                    IsCritical: critical,
                    Velocity: direction * speed,
                    RemainingTicks: lifeTicks,
                    Affliction: affliction,
                    BoutId: state.Bout?.BoutId ?? 0U,
                    DamageKind: skill.ScalingMode == SkillScalingMode.ArcaneSpell ? DamageKind.Magical : DamageKind.Physical,
                    Shooter: shot.Origin));
        }
    }
}
