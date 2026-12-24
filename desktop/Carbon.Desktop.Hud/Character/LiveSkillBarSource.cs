// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Data.Registry;
using Carbon.Desktop.Abstractions.World;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Hud.Character;

/// <summary>The local player's skill bar: the equipped skills they have learned.</summary>
internal sealed class LiveSkillBarSource : ISkillBarSource
{
    private readonly ushort[] _equipped = new ushort[HudBarLayout.SkillBarSlotCount];

    /// <inheritdoc/>
    public int LoadSlots(IWorldCombatView world, Span<ushort> skillIds, Span<int> slotIndices)
    {
        world.CopyEquippedSkillSlots(_equipped);
        DefinitionRegistry<ushort, SkillDefinition> skills = SkillBarWidget.ResolveSkills(world);
        int count = 0;
        for (int i = 0; i < _equipped.Length; i++)
        {
            ushort skillId = _equipped[i];
            if (skillId != 0 && skills.TryGet(skillId, out _) && world.GetSkillRank(skillId) > 0)
            {
                slotIndices[count] = i;
                skillIds[count] = skillId;
                count++;
            }
        }

        return count;
    }

    /// <inheritdoc/>
    public byte RankOf(IWorldCombatView world, ushort skillId) => world.GetSkillRank(skillId);

    /// <inheritdoc/>
    public float CooldownOf(IWorldCombatView world, SkillDefinition skill) => world.GetSkillCooldown(skill.Id);
}
