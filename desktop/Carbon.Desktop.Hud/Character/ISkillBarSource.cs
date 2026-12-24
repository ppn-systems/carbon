// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Hud.Character;

/// <summary>Where the skill bar reads its slots, ranks and waits: the player's (<see cref="LiveSkillBarSource"/>) or a sample.</summary>
public interface ISkillBarSource
{
    /// <summary>
    /// Writes the slots to show, left to right: each one's skill into <paramref name="skillIds"/> and its bar slot into
    /// <paramref name="slotIndices"/>. Both hold nine entries.
    /// </summary>
    /// <returns>How many slots show.</returns>
    int LoadSlots(IWorldCombatView world, Span<ushort> skillIds, Span<int> slotIndices);

    /// <summary>Gets the rank the skill is shown at.</summary>
    byte RankOf(IWorldCombatView world, ushort skillId);

    /// <summary>Gets the seconds the skill still waits.</summary>
    float CooldownOf(IWorldCombatView world, SkillDefinition skill);
}
