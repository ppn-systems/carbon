// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Progression.Skills;

namespace Carbon.Application.World.Progression;

/// <summary>Which learned skills sit on a player's skill bar (ADR-048). Called only under the world lock.</summary>
internal sealed class SkillBar(WorldTables tables, Action<PlayerState> markCharacterDirty)
{
    /// <summary>Assigns a learned active skill to a skill bar slot, or clears the slot with skill id 0.</summary>
    /// <param name="state">Player.</param>
    /// <param name="slotIndex">Bar slot, already checked to be below the number of slots.</param>
    /// <param name="skillId">Active skill to equip, or 0 to clear.</param>
    /// <returns>The outcome.</returns>
    public OpStatus TryEquip(PlayerState state, byte slotIndex, ushort skillId)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (skillId != 0)
        {
            if (!tables.Skills.TryGet(skillId, out SkillDefinition? equipDef) || equipDef.IsPassive)
            {
                return OpStatus.Invalid;
            }

            if (state.Progression.GetSkillRank(skillId) == 0)
            {
                return OpStatus.Forbidden;
            }
        }

        state.Progression.SetEquippedSkill(slotIndex, skillId);
        state.IsStatsDirty = true;
        markCharacterDirty(state);
        return OpStatus.Ok;
    }
}
