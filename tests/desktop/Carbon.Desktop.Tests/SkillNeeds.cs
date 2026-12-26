// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Character.Skills;
using Carbon.Progression.Config;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Tests;

/// <summary>What a hero without Power or Potential is asked for the next rank, from a training table.</summary>
internal static class SkillNeeds
{
    public static SkillNeed Of(SkillDefinition skill, byte rank, ProgressionConfig? progression) =>
        new(SkillRankRequirement.Check(progression?.SkillTraining, skill, rank, power: 0UL, creative: false), 0UL, 0UL, false);
}
