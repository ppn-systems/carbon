// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.IO;
using Carbon.Progression.Achievements;
using Carbon.Progression.Config;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Progression.Tests;

/// <summary>ADR-170 D4: a key left out of <c>progression.json</c> keeps the declared default, or is asked for by name.</summary>
public sealed class ProgressionLeftOutKeyTests
{
    private const string Document = "progression.json";

    [Theory]
    [InlineData("schemaVersion", 1)]
    [InlineData("maxLevel", 99)]
    [InlineData("armorMagicResistFraction", 0.5)]
    [InlineData("experience.kill.maxHealthFactor", 0.45)]
    [InlineData("experience.kill.levelFactor", 4)]
    [InlineData("experience.kill.minXp", 25)]
    [InlineData("experience.kill.nightMultiplier", 1.35)]
    [InlineData("experience.kill.levelDifference.graceLevels", 5)]
    [InlineData("experience.kill.levelDifference.penaltyPerLevel", 0.1)]
    [InlineData("experience.kill.levelDifference.minMultiplier", 0.1)]
    [InlineData("experience.kill.levelDifference.bonusPerLevel", 0.05)]
    [InlineData("experience.kill.levelDifference.maxMultiplier", 1.25)]
    [InlineData("attributeCosts.maxHealth.baseCost", 100)]
    [InlineData("attributeCosts.maxHealth.linearCost", 35)]
    [InlineData("attributeCosts.maxHealth.quadraticCost", 2)]
    [InlineData("skillTraining.maxDurationSeconds", 1_209_600)]
    [InlineData("skillTraining.maxSkipDiamondsCap", 400)]
    [InlineData("skillTraining.ranks.1.targetRank", 1)]
    [InlineData("skillTraining.ranks.1.scrollCount", 1)]
    [InlineData("powerRealms.tiers.0.tier", 1)]
    [InlineData("caps.critChance", 0.5)]
    [InlineData("caps.critDamage", 2.5)]
    [InlineData("caps.attackSpeed", 1.5)]
    [InlineData("caps.moveSpeed", 1.25)]
    [InlineData("mitigation.physical.perAttackerLevel", 5)]
    [InlineData("mitigation.magical.perAttackerLevel", 5)]
    [InlineData("mitigation.evasion.perAttackerLevel", 5)]
    public void LoadFromJson_KeyLeftOut_KeepsTheDeclaredDefault(string path, double expected)
    {
        ArgumentNullException.ThrowIfNull(path);
        ProgressionConfig config = ProgressionConfig.LoadFromJson(LeftOutKey.Without(Document, path));

        Number(LeftOutKey.At(config, path)).Should().BeApproximately(expected, 1e-6);
    }

    [Theory]
    [InlineData("mitigation.physical", 50, 5, 0.75)]
    [InlineData("mitigation.magical", 50, 5, 0.75)]
    [InlineData("mitigation.evasion", 100, 2, 0.3)]
    public void LoadFromJson_CurveLeftOut_KeepsTheDeclaredCurve(string path, double k, double perAttackerLevel, double cap)
    {
        ProgressionConfig config = ProgressionConfig.LoadFromJson(LeftOutKey.Without(Document, path));

        Number(LeftOutKey.At(config, path + ".k")).Should().BeApproximately(k, 1e-6);
        Number(LeftOutKey.At(config, path + ".perAttackerLevel")).Should().BeApproximately(perAttackerLevel, 1e-6);
        Number(LeftOutKey.At(config, path + ".cap")).Should().BeApproximately(cap, 1e-6);
    }

    [Theory]
    [InlineData("experience")]
    [InlineData("baseStats")]
    [InlineData("attributes")]
    [InlineData("attributeCosts")]
    [InlineData("skillTraining")]
    [InlineData("powerRealms")]
    [InlineData("caps")]
    [InlineData("mitigation")]
    [InlineData("experience.xpToNext")]
    [InlineData("experience.kill")]
    [InlineData("experience.kill.levelDifference")]
    [InlineData("skillTraining.ranks")]
    [InlineData("skillTraining.tierMultipliers")]
    [InlineData("skillTraining.singleplayerKillSeconds")]
    [InlineData("skillTraining.singleplayerKillEliteFactor")]
    [InlineData("skillTraining.singleplayerKillBossFactor")]
    [InlineData("skillTraining.singleplayerKillWorldBossFactor")]
    [InlineData("attributes.maxHealth")]
    [InlineData("attributes.maxMana")]
    [InlineData("attributes.attack")]
    [InlineData("attributes.spellPower")]
    [InlineData("attributes.defense")]
    [InlineData("attributes.magicResist")]
    [InlineData("attributes.maxStamina")]
    [InlineData("attributes.critical")]
    [InlineData("attributes.agility")]
    [InlineData("mitigation.physical.k")]
    [InlineData("mitigation.physical.cap")]
    [InlineData("mitigation.magical.k")]
    [InlineData("mitigation.magical.cap")]
    [InlineData("mitigation.evasion.k")]
    [InlineData("mitigation.evasion.cap")]
    public void LoadFromJson_RequiredKeyLeftOut_IsRefusedByName(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        Action load = () => ProgressionConfig.LoadFromJson(LeftOutKey.Without(Document, path));

        load.Should().Throw<InvalidDataException>().WithMessage($"progression.json*required*'{path.Split('.')[^1]}'*");
    }

    [Fact]
    public void LoadFromJson_TierCodeLeftOut_IsRefusedWithTheTier()
    {
        Action load = () => ProgressionConfig.LoadFromJson(LeftOutKey.Without(Document, "powerRealms.tiers.3.code"));

        load.Should().Throw<InvalidDataException>().WithMessage("progression.json powerRealms.tiers[3] must have a non-empty code.");
    }

    [Fact]
    public void Achievements_ListLeftOut_IsRefusedByName()
    {
        Action load = () => AchievementCatalog.LoadFromJson(LeftOutKey.Without("achievements.json", "achievements"));

        load.Should().Throw<InvalidDataException>().WithMessage("achievements.json*required*'achievements'*");
    }

    [Fact]
    public void Achievements_IdLeftOut_IsRefused()
    {
        Action load = () => AchievementCatalog.LoadFromJson(LeftOutKey.Without("achievements.json", "achievements.0.id"));

        load.Should().Throw<InvalidDataException>().WithMessage("achievements.json: id ''*");
    }

    private static double Number(object value) => Convert.ToDouble(value, CultureInfo.InvariantCulture);
}
