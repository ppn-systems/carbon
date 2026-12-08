// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Data.Registry;
using Carbon.Items.Progression.Skills;
using Carbon.Items.Catalog.Actors;
using Carbon.Items.Progression.Config;

namespace Carbon.Items.Progression;

/// <summary>
/// Skill point rewards and active skill evaluation via <see cref="SkillCatalog"/>; derived stats are computed by
/// <see cref="CharacterStatCalculator"/>. Experience, attribute points, stat growth and mitigation come from <c>progression.json</c>
/// (ADR-021); this class holds no balance table for them.
/// </summary>
public static class CharacterProgressionPolicy
{
    /// <summary>
    /// Level clamp for the legacy <see cref="WorldActorCatalog"/> tables. The character level cap comes from
    /// <c>progression.json</c> (<see cref="ProgressionConfig.MaxLevel"/>).
    /// </summary>
    public const ushort MaxLevel = 99;

    /// <summary>
    /// Returns the skill points required to upgrade a skill from <paramref name="currentRank"/> to the next rank
    /// (<c>1-&gt;2: 1 SP</c>, <c>2-&gt;3: 2 SP</c>, <c>3-&gt;4: 3 SP</c>, <c>4-&gt;5: 5 SP</c>).
    /// Active skills require a Skill Scroll at Rank <c>0-&gt;1</c>; passive masteries unlock at Rank <c>0-&gt;1</c> for <c>1 SP</c>.
    /// </summary>
    public static int GetUpgradeCost(byte currentRank) => currentRank switch
    {
        1 => 1,
        2 => 2,
        3 => 3,
        4 => 5,
        _ => 0,
    };

    /// <summary>Returns skill points required to advance <paramref name="currentRank"/>, including <c>0-&gt;1: 1 SP</c> for passives.</summary>
    public static int GetUpgradeCost(byte currentRank, bool isPassive) =>
        currentRank == 0 ? (isPassive ? 1 : 0) : GetUpgradeCost(currentRank);

    /// <summary>Returns cumulative skill points spent to reach <paramref name="rank"/> from Rank <c>1</c>.</summary>
    public static int GetCumulativeUpgradeCost(byte rank) => rank switch
    {
        <= 1 => 0,
        2 => 1,
        3 => 3,
        4 => 6,
        _ => 11 + ((rank - 5) * 5),
    };

    /// <summary>Returns cumulative skill points spent to reach <paramref name="rank"/>, including Rank <c>1</c> cost for passives.</summary>
    public static int GetCumulativeUpgradeCost(byte rank, bool isPassive) =>
        (isPassive && rank >= 1 ? 1 : 0) + GetCumulativeUpgradeCost(rank);

    /// <summary>
    /// Returns cumulative skill mastery points earned by <paramref name="level"/> (<c>1 SP</c> per level up to the
    /// active skill registry's upgrade cap).
    /// </summary>
    public static ushort GetTotalSkillPointsForLevel(
        ushort level,
        DefinitionRegistry<ushort, SkillDefinition>? skills = null)
    {
        int maxPoints = skills is null
            ? SkillCatalog.TotalUpgradeCost
            : SkillCatalog.ComputeTotalUpgradeCost(skills);
        return (ushort)Math.Min(maxPoints, Math.Max(1, (int)level));
    }

    /// <summary>Computes unspent skill points remaining for <paramref name="level"/> after <paramref name="state"/>.</summary>
    public static ushort GetUnspentSkillPoints(
        ushort level,
        CharacterProgressionState state,
        DefinitionRegistry<ushort, SkillDefinition>? skills = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        int total = GetTotalSkillPointsForLevel(level, skills);
        return (ushort)Math.Max(0, total - state.GetTotalSpentSkillPoints(skills));
    }

    /// <summary>Resolves rank-scaled combat &amp; resource specs for <paramref name="skillId"/> via <paramref name="skills"/> or <see cref="SkillCatalog.Skills"/>.</summary>
    public static bool TryGetSkillSpec(
        ushort skillId,
        byte rank,
        out SkillSpec spec,
        DefinitionRegistry<ushort, SkillDefinition>? skills = null)
    {
        if (!(skills ?? SkillCatalog.Skills).TryGet(skillId, out SkillDefinition? def))
        {
            spec = default;
            return false;
        }

        spec = def.EvaluateRank(rank);
        return true;
    }

    /// <summary>
    /// Evaluates whether <paramref name="skill"/> can be unlocked (passive rank <c>0-&gt;1</c>) or upgraded from
    /// <paramref name="currentRank"/>, outputting the next-rank SP <paramref name="cost"/>.
    /// </summary>
    public static bool CanUpgradeSkill(
        SkillDefinition skill,
        byte currentRank,
        ushort playerLevel,
        ushort unspentSkillPoints,
        out int cost)
    {
        ArgumentNullException.ThrowIfNull(skill);
        cost = 0;
        if (currentRank >= skill.MaxRank)
        {
            return false;
        }

        if (currentRank == 0 && (!skill.IsPassive || playerLevel < skill.MinLevel))
        {
            return false;
        }

        cost = GetUpgradeCost(currentRank, skill.IsPassive);
        return cost > 0 && unspentSkillPoints >= cost;
    }
}
