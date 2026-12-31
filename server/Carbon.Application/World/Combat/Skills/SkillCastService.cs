// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Core;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Players;
using Carbon.Application.World.Stamina;
using Carbon.Combat.Statuses;
using Carbon.Progression.Characters;
using Carbon.Progression.Skills;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Combat.Skills;

/// <summary>
/// A player casts a skill: whether it may be cast, what it costs, its waits, and then its effect. A press that casts
/// nothing costs nothing. Called only under the world lock.
/// </summary>
internal sealed class SkillCastService(
    WorldTables tables,
    SkillWaits waits,
    StaminaService stamina,
    PlayerRousing rousing,
    SkillAim aim,
    SkillEffects effects,
    WorldSimulation simulation)
{
    private readonly WorldTables _tables = tables ?? throw new ArgumentNullException(nameof(tables));
    private readonly SkillWaits _waits = waits ?? throw new ArgumentNullException(nameof(waits));
    private readonly StaminaService _stamina = stamina ?? throw new ArgumentNullException(nameof(stamina));
    private readonly PlayerRousing _rousing = rousing ?? throw new ArgumentNullException(nameof(rousing));
    private readonly SkillAim _aim = aim ?? throw new ArgumentNullException(nameof(aim));
    private readonly SkillEffects _effects = effects ?? throw new ArgumentNullException(nameof(effects));
    private readonly WorldSimulation _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));

    public void Cast(PlayerState state, ushort skillId)
    {
        // ADR-084: nothing acts before the countdown ends.
        if (state.Bout is { IsFighting: false })
        {
            return;
        }

        byte rank = state.Progression.GetSkillRank(skillId);
        if (rank == 0 || !IsEquipped(state.Progression, skillId) || !_tables.Skills.TryGet(skillId, out SkillDefinition? skill) ||
            !_waits.IsReady(state, skillId))
        {
            return;
        }

        // Asked before anything is spent: a refused dash costs nothing.
        if (_simulation.Entities.GetAttachmentStore<StatusEffectBuffer>().TryGet(state.Entity, out StatusEffectBuffer? statuses) &&
            StatusFold.ForbidsCast(skill.MovesCaster, statuses.ActiveControlMask))
        {
            return;
        }

        SkillSpec spec = skill.EvaluateRank(rank);
        float manaCost = spec.ComputeManaCost(state.Stats.MaxMana);
        float staminaCost = spec.ComputeStaminaCost(state.Stats.MaxStamina);
        if (state.CurrentMana < manaCost)
        {
            return;
        }

        // ADR-033: a skill's stamina cost goes through the meter, so exhaustion blocks it and the spend delays regen.
        if (!_stamina.TrySpend(state, staminaCost))
        {
            return;
        }

        _ = state.TrySpendMana(manaCost);
        state.IsStatsDirty = true;

        // A skill that is cast stands the player up and gives up protection; a press that casts nothing does neither (ADR-124 D3).
        _rousing.Rouse(state);
        _waits.Start(state, skillId, in spec);
        _effects.Apply(state, skill, in spec, rank, _aim.Land(state, skill, in spec));
    }

    private static bool IsEquipped(CharacterProgressionState progression, ushort skillId)
    {
        for (int i = 0; i < CharacterProgressionState.MaxEquippedSkillSlots; i++)
        {
            if (progression.GetEquippedSkill(i) == skillId)
            {
                return true;
            }
        }

        return false;
    }
}
