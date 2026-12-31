// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Hud.Character.Skills;

/// <summary>What the Skill Master offers for the skill whose page is open.</summary>
/// <param name="Drill">The training under way.</param>
/// <param name="Drilling">Whether it is this skill that is trained.</param>
/// <param name="Offered">Whether there is a next rank to train.</param>
/// <param name="Block">Why it is off.</param>
internal readonly record struct TrainingOffer(SkillDrill Drill, bool Drilling, bool Offered, TrainingBlock Block)
{
    public bool CanTrain => this.Offered && this.Block == TrainingBlock.None;

    public static TrainingOffer Of(IWorldCombatView combat, IWorldEconomyView economy, SkillDefinition skill)
    {
        SkillDrill drill = SkillDrill.Of(combat, economy);
        SkillNeed need = SkillNeed.Of(combat, skill, combat.Growth.GetSkillRank(skill.Id));
        TrainingBlock block = drill.Running ? TrainingBlock.Busy
            : need.LacksPower ? TrainingBlock.Power
            : need.LacksPotential ? TrainingBlock.Potential
            : TrainingBlock.None;
        return new TrainingOffer(drill, drill.SkillId == skill.Id, need.Listed, block);
    }
}
