// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Entropy;
using System;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.StatusEffects;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Primitives.Random;
using Carbon.Progression.Skills;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Combat;

/// <summary>The status effects a skill puts on its caster and on the monsters it reaches.</summary>
internal sealed class SkillStatusService
{
    private readonly WorldSimulation _simulation;
    private readonly StatusEffectService _statusEffects;
    private readonly GameplayEntropy _entropy;
    private readonly IWorldClock _clock;

    /// <summary>Initializes a new instance of the <see cref="SkillStatusService"/> class.</summary>
    public SkillStatusService(WorldSimulation simulation, StatusEffectService statusEffects, GameplayEntropy entropy, IWorldClock clock)
    {
        _simulation = simulation;
        _statusEffects = statusEffects;
        _entropy = entropy;
        _clock = clock;
    }

    /// <summary>Applies what a skill does to the player who cast it.</summary>
    public void ApplySelf(PlayerState state, SkillDefinition skill, in SkillSpec spec)
    {
        if (!_statusEffects.TryGetBuffer(state.Entity, out StatusEffectBuffer buffer))
        {
            buffer = _statusEffects.Attach(state.Entity);
        }

        if (skill.Tier2CleanseEffects is { Length: > 0 } cleanseKeys && spec.VisualTier >= 2)
        {
            for (int i = 0; i < cleanseKeys.Length; i++)
            {
                if (_statusEffects.Catalog.TryGetByKey(cleanseKeys[i], out StatusEffectDefinition cleanDef))
                {
                    _ = buffer.RemoveByEffectId(cleanDef.Id);
                }
            }
        }

        if (!string.IsNullOrEmpty(skill.ProcEffectKey) &&
            _statusEffects.Catalog.TryGetByKey(skill.ProcEffectKey, out StatusEffectDefinition buffDef))
        {
            _ = _statusEffects.Apply(state.Entity, buffDef, state.Entity, StatusSource.Skill, skill.Id, level: spec.ProcLevel);
        }

        if (!string.IsNullOrEmpty(skill.Tier3BonusEffectKey) &&
            spec.VisualTier >= 3 &&
            _statusEffects.Catalog.TryGetByKey(skill.Tier3BonusEffectKey, out StatusEffectDefinition bonusDef))
        {
            _ = _statusEffects.Apply(
                state.Entity,
                bonusDef,
                state.Entity,
                StatusSource.Skill,
                skill.Id,
                level: Math.Max((byte)1, skill.Tier3BonusEffectLevel));
        }
    }

    /// <summary>Rolls a skill's proc on each monster it reached.</summary>
    public void ApplyToMonsters(PlayerState state, SkillDefinition skill, in SkillSpec spec, ReadOnlySpan<Entity> targets)
    {
        if (string.IsNullOrEmpty(skill.ProcEffectKey) ||
            skill.ProcChance <= 0f ||
            !_statusEffects.Catalog.TryGetByKey(skill.ProcEffectKey, out StatusEffectDefinition procDef))
        {
            return;
        }

        // Tier 1 skills apply status at full chance only when designed with ProcChance; higher tiers scale level/reliability.
        float chance = Math.Clamp(skill.ProcChance + ((spec.VisualTier - 1) * 0.15f), 0f, 1f);
        for (int i = 0; i < targets.Length; i++)
        {
            Entity target = targets[i];
            if (!_simulation.Entities.IsAlive(target))
            {
                continue;
            }

            DeterministicRandom rng = _entropy.KeyAt(_clock.CurrentTick).CreateRandom(
                GameplayDomain.StatusProc,
                _clock.CurrentTick,
                skill.Id,
                (ulong)target.Id);
            if (rng.NextFloat() < chance)
            {
                _ = _statusEffects.Attach(target);
                _ = _statusEffects.Apply(target, procDef, state.Entity, StatusSource.Skill, skill.Id, level: spec.ProcLevel);
            }
        }
    }
}
