// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Text.Json;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Identity;
using Carbon.Data.Registry;
using Carbon.Items.Serialization;

namespace Carbon.Items.Progression;

/// <summary>
/// Immutable, data-driven skill catalog loaded from <c>resources/config/skills.json</c> (ADR-014, ADR-048).
/// </summary>
public sealed class SkillRules
{
    /// <summary>Config document name (<c>skills.json</c>).</summary>
    public const string DocumentName = "skills";

    /// <summary>Supported schema version.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>360-degree spinning cleave skill identifier.</summary>
    public const ushort WhirlwindId = 1;

    private const string EmbeddedResourceName = "Carbon.Items.Config.skills.json";

    private SkillRules(DefinitionRegistry<ushort, SkillDefinition> skills, int totalUpgradeCost, int totalLearnableRanks)
    {
        this.Skills = skills;
        this.TotalUpgradeCost = totalUpgradeCost;
        this.TotalLearnableRanks = totalLearnableRanks;
    }

    /// <summary>Gets the registered skill definitions.</summary>
    public DefinitionRegistry<ushort, SkillDefinition> Skills { get; }

    /// <summary>Gets the total cumulative skill points required to upgrade every registered skill to MaxRank.</summary>
    public int TotalUpgradeCost { get; }

    /// <summary>Gets the sum of <see cref="SkillDefinition.MaxRank"/> across all skills.</summary>
    public int TotalLearnableRanks { get; }

    /// <summary>Loads the build-time copy of <c>skills.json</c> embedded in <c>Carbon.Items</c>.</summary>
    public static SkillRules LoadShippedDefaults()
    {
        using Stream stream = typeof(SkillRules).Assembly.GetManifestResourceStream(EmbeddedResourceName)
            ?? throw new InvalidDataException($"Missing embedded resource '{EmbeddedResourceName}'.");
        using StreamReader reader = new(stream);
        return LoadFromJson(reader.ReadToEnd());
    }

    /// <summary>Parses and validates <c>skills.json</c>.</summary>
    /// <param name="json">JSON object text.</param>
    /// <returns>The validated skill rules.</returns>
    /// <exception cref="InvalidDataException">Thrown when the payload is empty, malformed, or invalid.</exception>
    public static SkillRules LoadFromJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("skills.json is empty.");
        }

        SkillCatalogDocument doc;
        try
        {
            doc = JsonSerializer.Deserialize(json, ItemsJsonContext.Default.SkillCatalogDocument)
                ?? throw new InvalidDataException("skills.json deserialized to null.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"skills.json is invalid JSON: {ex.Message}", ex);
        }

        if (doc.SchemaVersion != CurrentSchemaVersion)
        {
            throw new InvalidDataException($"skills.json schemaVersion {doc.SchemaVersion} is unsupported (expected {CurrentSchemaVersion}).");
        }

        if (doc.Skills.Count == 0)
        {
            throw new InvalidDataException("skills.json must define at least one skill.");
        }

        HashSet<ushort> seenIds = [];
        int totalUpgradeCost = 0;
        int totalLearnableRanks = 0;

        for (int i = 0; i < doc.Skills.Count; i++)
        {
            SkillDefinition skill = doc.Skills[i];
            if (skill.Id == 0)
            {
                throw new InvalidDataException("skills.json contains a skill with id 0.");
            }

            if (!seenIds.Add(skill.Id))
            {
                throw new InvalidDataException($"skills.json contains duplicate skill id {skill.Id}.");
            }

            if (string.IsNullOrWhiteSpace(skill.Code))
            {
                throw new InvalidDataException($"skills.json skill {skill.Id} must have a non-empty code.");
            }

            if (skill.MaxRank == 0)
            {
                throw new InvalidDataException($"skills.json skill '{skill.Code}' maxRank must be >= 1.");
            }

            totalLearnableRanks += skill.MaxRank;
            totalUpgradeCost += GetCumulativeUpgradeCost(skill.MaxRank, skill.IsPassive);
        }

        return new SkillRules(new DefinitionRegistry<ushort, SkillDefinition>(doc.Skills), totalUpgradeCost, totalLearnableRanks);
    }

    /// <summary>Looks up a skill by <paramref name="skillId"/>.</summary>
    public bool TryGet(ushort skillId, [NotNullWhen(true)] out SkillDefinition? skill) =>
        this.Skills.TryGet(skillId, out skill);

    /// <summary>Returns skill points required to advance <paramref name="currentRank"/>.</summary>
    public static int GetUpgradeCost(byte currentRank, bool isPassive = false) =>
        currentRank switch
        {
            0 => isPassive ? 1 : 0,
            1 => 1,
            2 => 2,
            3 => 3,
            4 => 5,
            _ => 0,
        };

    /// <summary>Returns cumulative skill points spent to reach <paramref name="rank"/>.</summary>
    public static int GetCumulativeUpgradeCost(byte rank, bool isPassive = false)
    {
        int baseCost = rank switch
        {
            <= 1 => 0,
            2 => 1,
            3 => 3,
            4 => 6,
            _ => 11 + ((rank - 5) * 5),
        };
        return (isPassive && rank >= 1 ? 1 : 0) + baseCost;
    }

    /// <summary>Computes unspent skill points remaining for <paramref name="level"/> after <paramref name="state"/>.</summary>
    public ushort GetUnspentSkillPoints(ushort level, CharacterProgressionState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        int total = Math.Min(this.TotalUpgradeCost, Math.Max(1, (int)level));
        return (ushort)Math.Max(0, total - state.GetTotalSpentSkillPoints());
    }

    /// <summary>Evaluates whether <paramref name="skill"/> can be unlocked or upgraded from <paramref name="currentRank"/>.</summary>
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

    /// <summary>Returns whether a character may learn and cast <paramref name="skill"/>.</summary>
    public static bool CanRaceAccessSkill(
        SkillDefinition skill,
        ushort raceId,
        ushort level,
        HeroArchetypeClass heroClass,
        CharacterTraits traits,
        CharacterSkillMask unlockedMask)
    {
        ArgumentNullException.ThrowIfNull(skill);
        if (CharacterSkillMasks.HasSkill(unlockedMask, skill.Id))
        {
            return true;
        }

        if (skill.IsAllowedForRace(raceId) && level >= skill.MinLevel)
        {
            return true;
        }

        return (traits & CharacterTraits.ClassAdvanced) != 0 && skill.RequiredClass == heroClass;
    }

    /// <summary>Collects every skill visible in the character's race skill book.</summary>
    public void CollectCharacterSkills(
        HeroArchetypeClass heroClass,
        CharacterTraits traits,
        CharacterSkillMask unlockedMask,
        List<SkillDefinition> destination,
        ushort raceId = 1)
    {
        ArgumentNullException.ThrowIfNull(destination);
        destination.Clear();

        ReadOnlySpan<SkillDefinition> all = this.Skills.All;
        for (int i = 0; i < all.Length; i++)
        {
            SkillDefinition skill = all[i];
            if (skill.IsAllowedForRace(raceId) ||
                CharacterSkillMasks.HasSkill(unlockedMask, skill.Id) ||
                ((traits & CharacterTraits.ClassAdvanced) != 0 && skill.RequiredClass == heroClass))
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
