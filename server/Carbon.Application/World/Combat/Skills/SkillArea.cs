// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Combat.Damage;
using Carbon.Application.World.Players;
using Carbon.Progression.Characters;
using Carbon.Progression.Skills;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Combat.Skills;

/// <summary>
/// A skill that lands on an area: one critical roll for all it reaches, only when it reaches anybody, then the blow and
/// the proc. Called only under the world lock.
/// </summary>
internal sealed class SkillArea(StrikeTargets targets, DuelBlows duel, MonsterDamage monsters, CriticalRolls criticals, SkillStatusService statuses)
{
    private readonly StrikeTargets _targets = targets ?? throw new ArgumentNullException(nameof(targets));
    private readonly DuelBlows _duel = duel ?? throw new ArgumentNullException(nameof(duel));
    private readonly MonsterDamage _monsters = monsters ?? throw new ArgumentNullException(nameof(monsters));
    private readonly CriticalRolls _criticals = criticals ?? throw new ArgumentNullException(nameof(criticals));
    private readonly SkillStatusService _statuses = statuses ?? throw new ArgumentNullException(nameof(statuses));
    private readonly Entity[] _damaged = new Entity[32];

    public void Strike(PlayerState state, SkillDefinition skill, in SkillSpec spec, in SkillShot shot, float damage, float critBonus)
    {
        float halfAngle = skill.EffectKind is SkillEffectKind.GroundNova or SkillEffectKind.DashStrike
            ? MathF.PI
            : spec.HalfAngleRad;

        if (state.Bout is not null)
        {
            if (_targets.CountOpponents(state, shot.Center, shot.Direction, spec.Radius, halfAngle) > 0)
            {
                bool critical = _criticals.Roll(state, critBonus);
                DamageKind kind = skill.ScalingMode == SkillScalingMode.ArcaneSpell ? DamageKind.Magical : DamageKind.Physical;
                ReadOnlySpan<Entity> struck = _duel.Strike(
                    state,
                    new PlayerBlow(
                        From: shot.Center,
                        Aim: shot.Direction,
                        Damage: CombatRoll.ApplyCritical(damage, critical, state.Stats.CritDamage),
                        IsCritical: critical,
                        KnockbackSpeed: skill.KnockbackSpeed,
                        IsWeaponStrike: false),
                    spec.Radius,
                    halfAngle,
                    kind);
                if (!struck.IsEmpty && state.Bout is not null)
                {
                    _statuses.ApplyToMonsters(state, skill, in spec, struck);
                }
            }

            return;
        }

        int count = _targets.FindMonsters(state, shot.Center, shot.Direction, spec.Radius, halfAngle);
        if (count > 0)
        {
            bool critical = _criticals.Roll(state, critBonus);
            _ = _monsters.ApplyMonsterHits(
                state,
                _targets.Found[..count],
                new PlayerBlow(
                    From: shot.Center,
                    Aim: shot.Direction,
                    Damage: CombatRoll.ApplyCritical(damage, critical, state.Stats.CritDamage),
                    IsCritical: critical,
                    KnockbackSpeed: skill.KnockbackSpeed),
                _damaged,
                out int damagedCount);
            if (damagedCount > 0)
            {
                _statuses.ApplyToMonsters(state, skill, in spec, _damaged.AsSpan(0, damagedCount));
            }
        }
    }
}
