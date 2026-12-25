// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Entities;
using Carbon.Data.Registry;

namespace Carbon.Progression.Skills;

/// <summary>
/// Active registry facade over data-driven <see cref="SkillBookCatalog"/> (<c>resources/config/skills.json</c>, ADR-048, ADR-069).
/// Human (<c>raceId = 1</c>) accesses all schools (Melee, Ranged, Magic, Survival) upon reaching <see cref="SkillDefinition.MinLevel"/>.
/// </summary>
public static class SkillCatalog
{
    /// <summary>360-degree spinning cleave skill identifier.</summary>
    public const ushort WhirlwindId = 1;

    /// <summary>Self restoration + stamina surge burst skill identifier.</summary>
    public const ushort VitalSurgeId = 3;

    /// <summary>Passive mastery boosting bare-hand unarmed damage and stun chance.</summary>
    public const ushort UnarmedMasteryId = 10;

    /// <summary>Passive mastery boosting melee sword damage and critical chance.</summary>
    public const ushort BladeMasteryId = 11;

    /// <summary>Passive mastery boosting magic staff spell damage and mana efficiency.</summary>
    public const ushort ArcaneFocusId = 12;

    /// <summary>Passive mastery boosting bow damage and arrow velocity.</summary>
    public const ushort BowMasteryId = 13;

    /// <summary>Passive mastery boosting woodcutting axe chop speed and combat damage.</summary>
    public const ushort AxeMasteryId = 14;

    /// <summary>Passive mastery boosting mining pickaxe harvest speed and combat damage.</summary>
    public const ushort PickaxeMasteryId = 15;

    private static readonly int s_embeddedTotalLearnableRanks = ComputeTotalLearnableRanks(SkillBookCatalog.Embedded);

    /// <summary>Built-in skills ordered cleanly for UI &amp; server lookup (backed by <see cref="SkillBookCatalog.Embedded"/>).</summary>
    public static DefinitionRegistry<ushort, SkillDefinition> Skills => SkillBookCatalog.Embedded;

    /// <summary>Total learnable mastery ranks summed across all embedded skills.</summary>
    public static int TotalLearnableRanks => s_embeddedTotalLearnableRanks;

    /// <summary>Computes total learnable mastery ranks summed across <paramref name="skills"/>.</summary>
    public static int ComputeTotalLearnableRanks(DefinitionRegistry<ushort, SkillDefinition> skills)
    {
        ArgumentNullException.ThrowIfNull(skills);
        int sum = 0;
        ReadOnlySpan<SkillDefinition> all = skills.All;
        for (int i = 0; i < all.Length; i++)
        {
            sum += all[i].MaxRank;
        }

        return sum;
    }

    /// <summary>
    /// Returns <see langword="true"/> when a character of <paramref name="raceId"/> at <paramref name="level"/>
    /// (or who has already unlocked it) may learn and cast <paramref name="skill"/> (ADR-048).
    /// </summary>
    public static bool CanRaceAccessSkill(
        SkillDefinition skill,
        ushort raceId,
        ushort level,
        CharacterSkillMask unlockedMask)
    {
        ArgumentNullException.ThrowIfNull(skill);
        _ = level;
        return CharacterSkillMasks.HasSkill(unlockedMask, skill.Id) || skill.IsAllowedForRace(raceId);
    }

    /// <summary>
    /// Collects every skill visible in the character's race skill book (sorted by <see cref="SkillDefinition.MinLevel"/>, then <see cref="SkillDefinition.Id"/>).
    /// </summary>
    public static void CollectCharacterSkills(
        CharacterSkillMask unlockedMask,
        List<SkillDefinition> destination,
        ushort raceId = 1,
        DefinitionRegistry<ushort, SkillDefinition>? skills = null)
    {
        ArgumentNullException.ThrowIfNull(destination);
        destination.Clear();

        ReadOnlySpan<SkillDefinition> all = (skills ?? Skills).All;
        for (int i = 0; i < all.Length; i++)
        {
            SkillDefinition skill = all[i];
            if (skill.IsAllowedForRace(raceId) || CharacterSkillMasks.HasSkill(unlockedMask, skill.Id))
            {
                destination.Add(skill);
            }
        }

        destination.Sort(static (a, b) =>
        {
            int cmp = a.MinLevel.CompareTo(b.MinLevel);
            return cmp != 0 ? cmp : a.Id.CompareTo(b.Id);
        });
    }
}
