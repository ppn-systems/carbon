// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Common.Frames;
using Carbon.Data.Registry;
using Carbon.Progression.Skills;

namespace Carbon.App.Hud.Character.Skills;

/// <summary>Which slots of the skill bar show: the equipped skills the character has learned (ADR-048).</summary>
internal sealed class SkillBarSlots
{
    private readonly ushort[] _equipped = new ushort[BottomBarLayout.SkillBarSlotCount];
    private readonly int[] _slots = new int[BottomBarLayout.SkillBarSlotCount];
    private readonly ushort[] _skills = new ushort[BottomBarLayout.SkillBarSlotCount];

    public int Count { get; private set; }

    /// <summary>Gets the slot of the bar the <paramref name="index"/>th shown one is.</summary>
    public int Slot(int index) => _slots[index];

    /// <summary>Gets the skill of the <paramref name="index"/>th shown slot.</summary>
    public ushort SkillId(int index) => _skills[index];

    public static DefinitionRegistry<ushort, SkillDefinition> Catalog(IWorldCombatView combat) => combat.Skills?.Current ?? SkillBookCatalog.Embedded;

    public int Load(IWorldCombatView combat)
    {
        combat.Growth.CopyEquippedSkillSlots(_equipped);
        this.Count = 0;
        for (int i = 0; i < _equipped.Length; i++)
        {
            if (IsShown(combat, _equipped[i]))
            {
                _slots[this.Count] = i;
                _skills[this.Count] = _equipped[i];
                this.Count++;
            }
        }

        return this.Count;
    }

    public static int CountShown(IWorldCombatView combat, Span<ushort> buffer)
    {
        combat.Growth.CopyEquippedSkillSlots(buffer);
        int count = 0;
        for (int i = 0; i < buffer.Length && i < BottomBarLayout.SkillBarSlotCount; i++)
        {
            if (IsShown(combat, buffer[i]))
            {
                count++;
            }
        }

        return count;
    }

    private static bool IsShown(IWorldCombatView combat, ushort skillId) =>
        skillId != 0 && Catalog(combat).TryGet(skillId, out _) && combat.Growth.GetSkillRank(skillId) > 0;
}
