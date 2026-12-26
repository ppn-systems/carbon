// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json.Serialization;
using Carbon.Primitives.Validation;
using Carbon.Progression.Characters;
using Carbon.Progression.Rewards;
using Carbon.Progression.Serialization;

namespace Carbon.Progression.Config;

/// <summary>
/// Character progression numbers loaded from <c>resources/config/progression.json</c> (ADR-021): read, checked and given
/// to the rules that stand over them, which <see cref="LoadFromJson"/> makes once. The server builds it from its config
/// snapshot and clients read the same synced document, so both sides evaluate identical numbers.
/// </summary>
public sealed class ProgressionConfig
{
    /// <summary>Name of the config document (<c>progression.json</c>).</summary>
    public const string DocumentName = "progression";

    /// <summary>Highest supported schema version.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Gets the schema version.</summary>
    [JsonInclude]
    public int SchemaVersion { get; internal set; } = CurrentSchemaVersion;

    /// <summary>Gets the maximum character level.</summary>
    [JsonInclude]
    public int MaxLevel { get; internal set; } = 99;

    /// <summary>Gets the experience curve and kill formula.</summary>
    [JsonRequired, JsonInclude]
    public ExperienceConfig Experience { get; internal set; } = new();

    /// <summary>Gets the level-1 stats of a character with no points and no gear.</summary>
    [JsonRequired, JsonInclude]
    public StatBlock BaseStats { get; internal set; } = new();

    /// <summary>Gets the stats gained per step in each direct attribute.</summary>
    [JsonRequired, JsonInclude]
    public AttributeEffectsConfig Attributes { get; internal set; } = new();

    /// <summary>Gets the per-attribute Potential (TN) cost curves and step caps (ADR-080).</summary>
    public required AttributeCostsConfig AttributeCosts { get; init; }

    /// <summary>Gets the 7-rank timed skill training &amp; multi-scroll configuration (ADR-080).</summary>
    [JsonRequired, JsonInclude]
    public SkillTrainingConfig SkillTraining { get; internal set; } = new();

    /// <summary>Gets the 12 Dark Fantasy power realm thresholds (ADR-080).</summary>
    [JsonRequired, JsonInclude]
    public PowerRealmConfig PowerRealms { get; internal set; } = new();

    /// <summary>Gets the stat caps.</summary>
    [JsonRequired, JsonInclude]
    public StatCapsConfig Caps { get; internal set; } = new();

    /// <summary>Gets the fraction of max health regenerated per second out of combat, on top of the flat regen.</summary>
    public float HealthRegenMaxHealthFraction { get; init; }

    /// <summary>Gets the fraction of max mana regenerated per second, on top of the flat regen.</summary>
    public float ManaRegenMaxManaFraction { get; init; }

    /// <summary>Gets the fraction of equipped armor defense that also counts as magic resist.</summary>
    [JsonInclude]
    public float ArmorMagicResistFraction { get; internal set; } = 0.5f;

    /// <summary>Gets the mitigation and evasion curves.</summary>
    [JsonRequired, JsonInclude]
    public MitigationConfig Mitigation { get; internal set; } = new();

    /// <summary>Gets the Power each monster stage stands for.</summary>
    [JsonIgnore]
    public PowerStageCurve StagePower { get; private set; } = null!;

    /// <summary>Gets what a kill and a hit pay.</summary>
    [JsonIgnore]
    public KillReward KillReward { get; private set; } = null!;

    /// <summary>Gets the price and the realm caps of attribute steps.</summary>
    [JsonIgnore]
    public AttributeSteps AttributeSteps { get; private set; } = null!;

    /// <summary>Parses, validates and prepares a <c>progression.json</c> payload.</summary>
    /// <param name="json">JSON object text.</param>
    /// <returns>The ready-to-use configuration.</returns>
    /// <exception cref="InvalidDataException">Thrown when the payload is empty, malformed or out of range.</exception>
    public static ProgressionConfig LoadFromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        ProgressionConfig config = RuleDocumentReader.Read(json, ProgressionJsonContext.Default.ProgressionConfig, "progression.json");

        config.Validate();
        config.BuildRules();
        return config;
    }

    /// <summary>Loads the copy of <c>progression.json</c> embedded at build time (tests and config-less hosts).</summary>
    /// <returns>The shipped configuration.</returns>
    public static ProgressionConfig LoadShippedDefaults()
    {
        using Stream stream = typeof(ProgressionConfig).Assembly.GetManifestResourceStream("Carbon.Progression.Config.progression.json")
            ?? throw new InvalidOperationException("Embedded default config 'progression.json' is missing.");
        using StreamReader reader = new(stream);
        return LoadFromJson(reader.ReadToEnd());
    }

    /// <summary>Checks every value against its allowed range.</summary>
    /// <exception cref="InvalidDataException">Thrown when a value is out of range or tables are inconsistent.</exception>
    public void Validate()
    {
        if (this.SchemaVersion < 1 || this.SchemaVersion > CurrentSchemaVersion)
        {
            throw new InvalidDataException($"progression.json schemaVersion {this.SchemaVersion} is not supported (max {CurrentSchemaVersion}).");
        }

        if (this.MaxLevel < 2 || this.MaxLevel > 999)
        {
            throw new InvalidDataException("progression.json maxLevel must be in [2, 999].");
        }

        if (this.Experience is null || this.BaseStats is null || this.Attributes is null || this.AttributeCosts is null ||
            this.Caps is null || this.Mitigation is null || this.Experience.Kill?.LevelDifference is null ||
            this.Experience.XpToNext is null)
        {
            throw new InvalidDataException("progression.json is missing a section.");
        }

        this.ValidateExperience();
        this.ValidateStats();
        this.Mitigation.Physical.Validate("physical");
        this.Mitigation.Magical.Validate("magical");
        this.Mitigation.Evasion.Validate("evasion");
        if (this.PowerRealms is null)
        {
            throw new InvalidDataException("progression.json is missing powerRealms.");
        }

        this.PowerRealms.Validate();
        if (this.SkillTraining?.Ranks is null || this.SkillTraining.TierMultipliers is null)
        {
            throw new InvalidDataException("progression.json is missing skillTraining.");
        }
    }

    private void ValidateExperience()
    {
        IReadOnlyList<XpAnchor> anchors = this.Experience.XpToNext;
        if (anchors.Count == 0 || anchors[0] is null || anchors[0].Level != 1)
        {
            throw new InvalidDataException("progression.json experience.xpToNext must start at level 1.");
        }

        for (int i = 0; i < anchors.Count; i++)
        {
            XpAnchor a = anchors[i] ?? throw new InvalidDataException("progression.json experience.xpToNext has a null anchor.");
            if (a.Xp < 1 || a.Xp > uint.MaxValue)
            {
                throw new InvalidDataException($"progression.json xpToNext at level {a.Level} must be in [1, {uint.MaxValue}].");
            }

            if (i > 0 && (a.Level <= anchors[i - 1].Level || a.Xp <= anchors[i - 1].Xp))
            {
                throw new InvalidDataException("progression.json experience.xpToNext must be strictly increasing in level and xp.");
            }
        }

        if (anchors[^1].Level < this.MaxLevel - 1 || anchors[^1].Level >= this.MaxLevel)
        {
            throw new InvalidDataException($"progression.json experience.xpToNext must end exactly at level {this.MaxLevel - 1}, the last level that can level up.");
        }

        KillExperienceConfig kill = this.Experience.Kill;
        LevelDifferenceConfig diff = kill.LevelDifference;
        if (!(kill.MaxHealthFactor >= 0f && kill.MaxHealthFactor <= 100f) ||
            !(kill.LevelFactor >= 0f && kill.LevelFactor <= 10_000f) ||
            !(kill.MinXp >= 0f && (kill.MaxXp == 0f || (kill.MinXp <= kill.MaxXp && kill.MaxXp <= 1_000_000_000f))) ||
            !(kill.NightMultiplier >= 1f && kill.NightMultiplier <= 10f))
        {
            throw new InvalidDataException("progression.json experience.kill is out of range (factors >= 0, minXp <= maxXp, multipliers >= 1).");
        }

        if (diff.GraceLevels < 0 || diff.GraceLevels > 100 ||
            !(diff.PenaltyPerLevel >= 0f && diff.PenaltyPerLevel <= 1f) ||
            !(diff.MinMultiplier >= 0f && diff.MinMultiplier <= 1f) ||
            !(diff.BonusPerLevel >= 0f && diff.BonusPerLevel <= 1f) ||
            !(diff.MaxMultiplier >= 1f && diff.MaxMultiplier <= 10f))
        {
            throw new InvalidDataException("progression.json experience.kill.levelDifference is out of range.");
        }
    }

    private void ValidateStats()
    {
        StatBlock b = this.BaseStats;
        b.ValidateGrowth("baseStats");
        if (b.MaxHealth < 1f || b.Attack < 1f || b.SpellPower < 1f || b.CritDamage < 1f || b.AttackSpeed < 1f || b.MoveSpeed < 1f)
        {
            throw new InvalidDataException("progression.json baseStats needs maxHealth >= 1 and attack, spellPower, critDamage, attackSpeed, moveSpeed >= 1.");
        }

        this.Attributes.MaxHealth.ValidateGrowth("attributes.maxHealth");
        this.Attributes.MaxMana.ValidateGrowth("attributes.maxMana");
        this.Attributes.Attack.ValidateGrowth("attributes.attack");
        this.Attributes.SpellPower.ValidateGrowth("attributes.spellPower");
        this.Attributes.Defense.ValidateGrowth("attributes.defense");
        this.Attributes.MagicResist.ValidateGrowth("attributes.magicResist");
        this.Attributes.MaxStamina.ValidateGrowth("attributes.maxStamina");
        this.Attributes.Critical.ValidateGrowth("attributes.critical");
        this.Attributes.Agility.ValidateGrowth("attributes.agility");
        this.AttributeCosts.Validate();

        StatCapsConfig c = this.Caps;
        if (!(c.CritChance > 0f && c.CritChance <= 1f) ||
            !(c.CritDamage >= b.CritDamage && c.CritDamage <= 10f) ||
            !(c.AttackSpeed >= 1f && c.AttackSpeed <= 3f) ||
            !(c.MoveSpeed >= 1f && c.MoveSpeed <= 2f))
        {
            throw new InvalidDataException("progression.json caps out of range (critChance (0,1], critDamage >= base, attackSpeed [1,3], moveSpeed [1,2]).");
        }

        if (!(this.HealthRegenMaxHealthFraction >= 0f && this.HealthRegenMaxHealthFraction <= 0.2f) ||
            !(this.ManaRegenMaxManaFraction >= 0f && this.ManaRegenMaxManaFraction <= 0.2f) ||
            !(this.ArmorMagicResistFraction >= 0f && this.ArmorMagicResistFraction <= 2f))
        {
            throw new InvalidDataException("progression.json healthRegenMaxHealthFraction and manaRegenMaxManaFraction must be in [0, 0.2] and armorMagicResistFraction in [0, 2].");
        }
    }

    private void BuildRules()
    {
        this.StagePower = new PowerStageCurve(this.Experience.XpToNext, this.MaxLevel);
        this.KillReward = new KillReward(this.Experience.Kill);
        this.AttributeSteps = new AttributeSteps(this.AttributeCosts, this.PowerRealms, this.Attributes);
    }
}
