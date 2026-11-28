// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Catalog;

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

    /// <summary>Maximum mastery rank per active skill.</summary>
    public const byte MaxSkillRank = 5;

    /// <summary>
    /// Returns cumulative skill mastery points earned by <paramref name="level"/> (<c>1 SP</c> at Lv.1,
    /// <c>+1</c> per level, capped at total spendable skill ranks across <see cref="SkillCatalog"/>).
    /// </summary>
    public static ushort GetTotalSkillPointsForLevel(ushort level) =>
        (ushort)Math.Min(SkillCatalog.TotalLearnableRanks, Math.Max(1, (int)level));

    /// <summary>Computes unspent skill points remaining for <paramref name="level"/> after <paramref name="state"/>.</summary>
    public static ushort GetUnspentSkillPoints(ushort level, CharacterProgressionState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        int total = GetTotalSkillPointsForLevel(level);
        return (ushort)Math.Max(0, total - state.GetTotalSpentSkillPoints());
    }

    /// <summary>Resolves baseline Rank 1 specs for <paramref name="skillId"/> via <see cref="SkillCatalog"/>.</summary>
    public static bool TryGetSkillSpec(ushort skillId, out SkillSpec spec) =>
        TryGetSkillSpec(skillId, rank: 1, out spec);

    /// <summary>Resolves rank-scaled combat &amp; resource specs for <paramref name="skillId"/> via <see cref="SkillCatalog"/>.</summary>
    public static bool TryGetSkillSpec(ushort skillId, byte rank, out SkillSpec spec)
    {
        if (!SkillCatalog.Skills.TryGet(skillId, out SkillDefinition? def))
        {
            spec = default;
            return false;
        }

        spec = def.EvaluateRank(rank);
        return true;
    }

    /// <summary>Returns MP cost, Stamina cost, cooldown seconds, and base name for <paramref name="skillId"/>.</summary>
    public static bool TryGetSkillSpec(
        ushort skillId,
        out string displayName,
        out float manaCost,
        out float staminaCost,
        out float cooldownSeconds)
    {
        if (TryGetSkillSpec(skillId, rank: 1, out SkillSpec spec))
        {
            displayName = spec.DisplayName;
            manaCost = spec.ManaCost;
            staminaCost = spec.StaminaCost;
            cooldownSeconds = spec.CooldownSeconds;
            return true;
        }

        displayName = string.Empty;
        manaCost = 0f;
        staminaCost = 0f;
        cooldownSeconds = 0f;
        return false;
    }
}
