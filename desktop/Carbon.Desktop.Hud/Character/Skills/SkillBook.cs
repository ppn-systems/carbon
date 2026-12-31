// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Hud.Character.Skills;

/// <summary>The skills of the character's race, active and passive, and the one whose page is open.</summary>
internal sealed class SkillBook
{
    private ushort _chosen;

    public List<SkillDefinition> All { get; } = new(16);

    public List<SkillDefinition> Active { get; } = new(12);

    public List<SkillDefinition> Passive { get; } = new(8);

    /// <summary>Gets the skill whose page is open, or <see langword="null"/> before the skills are known.</summary>
    public SkillDefinition? Chosen { get; private set; }

    /// <summary>Lets the next <see cref="Populate"/> open the page a window just opened shows.</summary>
    public void Forget() => _chosen = 0;

    public void Choose(SkillDefinition skill)
    {
        _chosen = skill.Id;
        this.Chosen = skill;
    }

    /// <summary>
    /// Lists the skills; with none chosen, opens the one in training, else the first learned, else the first, in the
    /// order of the wall.
    /// </summary>
    public void Populate(IWorldCombatView combat)
    {
        _ = PlayerModalTabs.HasClassSkills(combat, this.All);
        this.Active.Clear();
        this.Passive.Clear();
        for (int i = 0; i < this.All.Count; i++)
        {
            (this.All[i].IsPassive ? this.Passive : this.Active).Add(this.All[i]);
        }

        this.Chosen = this.Find(_chosen) ?? this.Find(combat.Growth.TrainingSkillId) ?? FirstLearned(combat.Growth,
            this.Active) ?? FirstLearned(combat.Growth, this.Passive) ??
            (this.Active.Count > 0 ? this.Active[0] : this.All.Count > 0 ? this.All[0] : null);
        _chosen = this.Chosen?.Id ?? 0;
    }

    public SkillDefinition? Find(ushort skillId)
    {
        for (int i = 0; skillId != 0 && i < this.All.Count; i++)
        {
            if (this.All[i].Id == skillId)
            {
                return this.All[i];
            }
        }

        return null;
    }

    private static SkillDefinition? FirstLearned(IHeroGrowth growth, List<SkillDefinition> skills)
    {
        for (int i = 0; i < skills.Count; i++)
        {
            if (growth.GetSkillRank(skills[i].Id) > 0)
            {
                return skills[i];
            }
        }

        return null;
    }
}
