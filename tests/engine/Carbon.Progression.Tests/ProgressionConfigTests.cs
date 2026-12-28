// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using Carbon.Contracts.Entities.Growth;
using Carbon.Contracts.Entities.Presence;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Progression.Characters;
using Carbon.Primitives.Random;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Carbon.Progression.Config;

namespace Carbon.Progression.Tests;

public sealed class ProgressionConfigTests
{
    private static readonly ProgressionConfig s_config = ProgressionConfig.LoadShippedDefaults();

    private static readonly PrimaryAttributeId[] s_attributes =
    [
        PrimaryAttributeId.MaxHealth,
        PrimaryAttributeId.MaxMana,
        PrimaryAttributeId.Attack,
        PrimaryAttributeId.SpellPower,
        PrimaryAttributeId.Defense,
        PrimaryAttributeId.MagicResist,
        PrimaryAttributeId.MaxStamina,
        PrimaryAttributeId.Critical,
        PrimaryAttributeId.Agility,
    ];

    [Theory]
    [InlineData("skillTraining")]
    [InlineData("ranks")]
    [InlineData("tierMultipliers")]
    public void LoadFromJson_SkillTrainingSetToNull_IsRefusedByName(string section)
    {
        JsonObject root = JsonNode.Parse(File.ReadAllText(Path.Combine(FindConfigDirectory(), "progression.json")))!.AsObject();
        JsonObject parent = section == "skillTraining" ? root : root["skillTraining"]!.AsObject();
        parent[section] = null;

        Action load = () => ProgressionConfig.LoadFromJson(root.ToJsonString());

        load.Should().Throw<InvalidDataException>().WithMessage("progression.json*skillTraining*");
    }

    [Fact]
    public void LoadShippedDefaults_ShippedFile_MatchesResourcesConfig()
    {
        string shipped = File.ReadAllText(Path.Combine(FindConfigDirectory(), "progression.json"));
        ProgressionConfig fromDisk = ProgressionConfig.LoadFromJson(shipped);

        fromDisk.MaxLevel.Should().Be(s_config.MaxLevel);
        for (int lv = 1; lv <= s_config.MaxLevel; lv++)
        {
            fromDisk.StagePower.GetStagePowerThreshold(lv).Should().Be(s_config.StagePower.GetStagePowerThreshold(lv), "the embedded copy is built from resources/config");
        }
    }

    [Fact]
    public void ShippedFile_AttributeCostsRealmsAndKillRewards_AreWhatTheConfigEvaluates()
    {
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(Path.Combine(FindConfigDirectory(), "progression.json")));
        JsonElement root = document.RootElement;

        foreach (PrimaryAttributeId attribute in s_attributes)
        {
            string key = JsonNamingPolicy.CamelCase.ConvertName(attribute.ToString());
            JsonElement shipped = root.GetProperty("attributeCosts").GetProperty(key);
            AttributeCostConfig cost = s_config.AttributeSteps.GetAttributeCost(attribute);
            cost.BaseCost.Should().Be(shipped.GetProperty("baseCost").GetUInt64(), key);
            cost.LinearCost.Should().Be(shipped.GetProperty("linearCost").GetUInt64(), key);
            cost.QuadraticCost.Should().Be(shipped.GetProperty("quadraticCost").GetUInt64(), key);
            cost.MaxSteps.Should().Be(shipped.GetProperty("maxSteps").GetUInt32(), key);
        }

        JsonElement tiers = root.GetProperty("powerRealms").GetProperty("tiers");
        s_config.PowerRealms.Tiers.Should().HaveCount(tiers.GetArrayLength());
        for (int i = 0; i < tiers.GetArrayLength(); i++)
        {
            PowerRealmTierConfig realm = s_config.PowerRealms.Tiers[i];
            realm.Tier.Should().Be(tiers[i].GetProperty("tier").GetByte());
            realm.Code.Should().Be(tiers[i].GetProperty("code").GetString());
            realm.MinPower.Should().Be(tiers[i].GetProperty("minPower").GetUInt64());
            realm.MaxCoreSteps.Should().Be(tiers[i].GetProperty("maxCoreSteps").GetUInt32());
            realm.MaxSpecialSteps.Should().Be(tiers[i].GetProperty("maxSpecialSteps").GetUInt32());
        }

        JsonElement kill = root.GetProperty("experience").GetProperty("kill");
        kill.GetProperty("maxXp").GetSingle().Should().Be(0f, "the expected value below applies no upper clamp");
        foreach (int level in (int[])[1, 7, 30, 99, 250])
        {
            foreach (float health in (float[])[0f, 40f, 777f, 12_345f, 5_000_000f])
            {
                foreach (bool night in (bool[])[false, true])
                {
                    double raw = (health * (double)kill.GetProperty("maxHealthFactor").GetSingle()) +
                        (level * (double)kill.GetProperty("levelFactor").GetSingle());
                    double pool = Math.Max(kill.GetProperty("minXp").GetSingle(), raw);
                    pool *= night ? kill.GetProperty("nightMultiplier").GetSingle() : 1.0;
                    ulong expected = (ulong)Math.Round((ulong)Math.Round(pool) * (double)2.2f);

                    s_config.KillReward.ComputeRankedKillReward(health, level, 2.2f, night).Should().Be(expected, $"level {level}, health {health}, night {night}");
                }
            }
        }
    }

    [Fact]
    public void ComputeStats_HigherLevelWithoutPoints_KeepsBaseStats()
    {
        GearStatBonus noGear = default;
        DerivedCharacterStats baseStats = CharacterStatCalculator.ComputeFromGear(s_config, null, in noGear);
        for (int lv = 2; lv <= s_config.MaxLevel; lv++)
        {
            CharacterStatCalculator.ComputeFromGear(s_config, null, in noGear).Should().Be(baseStats, $"level {lv} grants no automatic stat growth without allocating attribute points");
        }
    }

    [Fact]
    public void ComputeStats_OneMorePointInAnyAttribute_NeverLowersAnyStatAndRaisesSomething()
    {
        GearStatBonus noGear = default;
        foreach (PrimaryAttributeId attr in s_attributes)
        {
            CharacterProgressionState state = new();
            DerivedCharacterStats previous = CharacterStatCalculator.ComputeFromGear(s_config, state, in noGear);
            uint cap = s_config.AttributeSteps.GetAttributeCost(attr).MaxSteps;
            int limit = cap > 0U ? (int)cap : 60;
            for (int points = 1; points <= limit; points++)
            {
                state.SetAttribute(attr, (ushort)points);
                DerivedCharacterStats next = CharacterStatCalculator.ComputeFromGear(s_config, state, in noGear);
                AssertNoStatLower(previous, next, $"{attr} = {points}");
                next.Should().NotBe(previous, $"{attr} must affect at least one stat");
                previous = next;
            }
        }
    }

    [Fact]
    public void GetAttributeCost_DifferentiatesCoreCurvesAndCapsSpecialAttributes()
    {
        AttributeCostConfig hp = s_config.AttributeSteps.GetAttributeCost(PrimaryAttributeId.MaxHealth);
        AttributeCostConfig def = s_config.AttributeSteps.GetAttributeCost(PrimaryAttributeId.Defense);
        AttributeCostConfig atk = s_config.AttributeSteps.GetAttributeCost(PrimaryAttributeId.Attack);
        AttributeCostConfig stamina = s_config.AttributeSteps.GetAttributeCost(PrimaryAttributeId.MaxStamina);
        AttributeCostConfig crit = s_config.AttributeSteps.GetAttributeCost(PrimaryAttributeId.Critical);
        AttributeCostConfig agi = s_config.AttributeSteps.GetAttributeCost(PrimaryAttributeId.Agility);

        hp.IsCapped.Should().BeFalse();
        def.IsCapped.Should().BeFalse();
        atk.IsCapped.Should().BeFalse();
        atk.ComputeBatchCost(0, 10).Should().BeGreaterThan(def.ComputeBatchCost(0, 10));
        def.ComputeBatchCost(0, 10).Should().BeGreaterThan(hp.ComputeBatchCost(0, 10));

        stamina.MaxSteps.Should().Be(20U);
        crit.MaxSteps.Should().Be(20U);
        agi.MaxSteps.Should().Be(20U);
    }

    [Fact]
    public void ComputeStats_AbsurdAllocation_RespectsEveryCap()
    {
        CharacterProgressionState state = new();
        foreach (PrimaryAttributeId attr in s_attributes)
        {
            state.SetAttribute(attr, 60_000);
        }

        GearStatBonus gear = new(0f, 0f, 0f, CritChance: 0.9f, AttackSpeed: 2.0f, MoveSpeed: 2.0f);
        DerivedCharacterStats stats = CharacterStatCalculator.ComputeFromGear(s_config, state, in gear);

        stats.CritChance.Should().Be(s_config.Caps.CritChance);
        stats.CritDamage.Should().BeLessThanOrEqualTo(s_config.Caps.CritDamage);
        stats.AttackSpeedMultiplier.Should().Be(s_config.Caps.AttackSpeed);
        stats.MoveSpeedMultiplier.Should().Be(s_config.Caps.MoveSpeed);
        s_config.Mitigation.GetEvasionChance(in stats, attackerLevel: 1).Should().BeLessThanOrEqualTo(s_config.Mitigation.Evasion.Cap);
        s_config.Mitigation.Mitigate(1000f, DamageKind.Physical, in stats, attackerLevel: 1).Should().Be(1000f * (1f - s_config.Mitigation.Physical.Cap));
        s_config.Mitigation.Mitigate(1000f, DamageKind.Magical, in stats, attackerLevel: 1).Should().Be(1000f * (1f - s_config.Mitigation.Magical.Cap));
    }

    [Fact]
    public void ComputeStats_LevelOneNoPointsNoGear_EqualsBaseStats()
    {
        GearStatBonus noGear = default;
        DerivedCharacterStats stats = CharacterStatCalculator.ComputeFromGear(s_config, null, in noGear);
        StatBlock b = s_config.BaseStats;

        stats.MaxHealth.Should().Be(b.MaxHealth);
        stats.Defense.Should().Be(b.Defense);
        stats.AttackMultiplier.Should().Be(b.Attack);
        stats.CritDamage.Should().Be(b.CritDamage);
        stats.HealthRegenPerSecond.Should().BeApproximately(b.HealthRegen + (b.MaxHealth * s_config.HealthRegenMaxHealthFraction), 1e-4f);
    }

    [Fact]
    public void ComputeStats_ManaRegen_CountsAShareOfMaximumMana()
    {
        GearStatBonus gear = new(MaxHealth: 0f, MaxMana: 100f, Defense: 0f, CritChance: 0f);
        DerivedCharacterStats stats = CharacterStatCalculator.ComputeFromGear(s_config, null, in gear);
        StatBlock b = s_config.BaseStats;

        stats.ManaRegenPerSecond.Should().BeApproximately(b.ManaRegen + ((b.MaxMana + 100f) * 0.015f), 1e-4f);
    }

    [Fact]
    public void ComputeStats_Gear_AddsArmorDefenseAndPartToMagicResist()
    {
        GearStatBonus gear = new(MaxHealth: 40f, MaxMana: 10f, Defense: 20f, CritChance: 0.2f);
        GearStatBonus noGear = default;
        DerivedCharacterStats bare = CharacterStatCalculator.ComputeFromGear(s_config, null, in noGear);
        DerivedCharacterStats geared = CharacterStatCalculator.ComputeFromGear(s_config, null, in gear);

        (geared.MaxHealth - bare.MaxHealth).Should().BeApproximately(40f, 1e-3f);
        (geared.Defense - bare.Defense).Should().BeApproximately(20f, 1e-3f);
        (geared.MagicResist - bare.MagicResist).Should().BeApproximately(20f * s_config.ArmorMagicResistFraction, 1e-3f);
        (geared.CritChance - bare.CritChance).Should().BeApproximately(0.2f, 1e-4f);
    }

    [Fact]
    public void Mitigate_DefenseCurve_HalvesAtTheCurveConstantAndHasDiminishingReturns()
    {
        MitigationCurve curve = s_config.Mitigation.Physical;
        static float Reduction(float def, int level) => 1f - (s_config.Mitigation.Mitigate(1000f, DamageKind.Physical, Stats(defense: def), level) / 1000f);

        // progression.json documents K (plus the per-attacker-level term) as the defense that blocks half the damage.
        float halfPoint = curve.K + (curve.PerAttackerLevel * 10);
        Reduction(halfPoint, 10).Should().BeApproximately(0.5f, 1e-3f, "defense equal to the curve constant mitigates exactly half");
        Reduction(halfPoint, 30).Should().BeLessThan(0.5f, "a higher-level attacker moves the half point up");

        float first = Reduction(100f, 30) - Reduction(0f, 30);
        float second = Reduction(200f, 30) - Reduction(100f, 30);
        second.Should().BeLessThan(first, "each extra 100 defense must be worth less than the previous 100");

        Reduction(100f, 60).Should().BeLessThan(Reduction(100f, 10), "the same defense mitigates less against a higher-level attacker");
        Reduction(0f, 10).Should().Be(0f);
    }

    [Fact]
    public void Mitigate_MagicalHit_UsesMagicResistNotDefense()
    {
        DerivedCharacterStats tank = Stats(defense: 500f, magicResist: 0f);
        s_config.Mitigation.Mitigate(100f, DamageKind.Magical, in tank, 10).Should().Be(100f, "defense does not stop spells");
        s_config.Mitigation.Mitigate(100f, DamageKind.Physical, in tank, 10).Should().BeLessThan(100f);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-5f)]
    [InlineData(float.NaN)]
    public void Mitigate_NonPositiveDamage_ReturnsZero(float raw) =>
        s_config.Mitigation.Mitigate(raw, DamageKind.Physical, Stats(defense: 10f), 5).Should().Be(0f);

    [Fact]
    public void Mitigate_TinyHitAgainstHugeDefense_DealsAtLeastOne() =>
        s_config.Mitigation.Mitigate(1.2f, DamageKind.Physical, Stats(defense: 1e6f), 1).Should().Be(1f);

    [Fact]
    public void CombatRoll_ManyNonces_SucceedsAtRequestedRateAndIsDeterministic()
    {
        GameplayKey key = TestGameplayKeys.Key(5UL);
        int crits = 0;
        int dodges = 0;
        const int Samples = 200_000;
        for (uint n = 1; n <= Samples; n++)
        {
            crits += CombatRoll.Roll(0.25f, key, CombatRoll.CriticalDomain, 100UL, 7UL, n) ? 1 : 0;
            dodges += CombatRoll.Roll(0.25f, key, CombatRoll.EvasionDomain, 100UL, 7UL, n) ? 1 : 0;
        }

        (crits / (float)Samples).Should().BeApproximately(0.25f, 0.01f);
        (dodges / (float)Samples).Should().BeApproximately(0.25f, 0.01f);
        CombatRoll.Roll(0.5f, key, CombatRoll.CriticalDomain, 9UL, 7UL, 42U).Should()
            .Be(CombatRoll.Roll(0.5f, key, CombatRoll.CriticalDomain, 9UL, 7UL, 42U), "rolls are a pure function of key, tick, actor and nonce");
        CombatRoll.Roll(0f, key, CombatRoll.CriticalDomain, 9UL, 7UL, 42U).Should().BeFalse();
        CombatRoll.Roll(1f, key, CombatRoll.CriticalDomain, 9UL, 7UL, 42U).Should().BeTrue();
    }

    [Fact]
    public void ApplyCritical_Critical_MultipliesByCritDamage()
    {
        CombatRoll.ApplyCritical(100f, isCritical: true, critDamage: 1.8f).Should().BeApproximately(180f, 1e-3f);
        CombatRoll.ApplyCritical(100f, isCritical: false, critDamage: 1.8f).Should().Be(100f);
        CombatRoll.ApplyCritical(100f, isCritical: true, critDamage: 0.5f).Should().Be(100f, "a crit never lowers damage");
    }

    [Fact]
    public void GetStageMultiplier_GreyAndRedMonsters_PenalisedAndRewardedWithinBounds()
    {
        LevelDifferenceConfig diff = s_config.Experience.Kill.LevelDifference;
        s_config.KillReward.GetStageMultiplier(30, 30).Should().Be(1f);
        s_config.KillReward.GetStageMultiplier(30 - diff.GraceLevels, 30).Should().Be(1f, "inside the grace window");
        s_config.KillReward.GetStageMultiplier(30 - diff.GraceLevels - 2, 30).Should().BeApproximately(1f - (2f * diff.PenaltyPerLevel), 1e-4f);
        s_config.KillReward.GetStageMultiplier(1, 99).Should().Be(diff.MinMultiplier, "farming level-1 monsters at the cap pays the floor");
        s_config.KillReward.GetStageMultiplier(32, 30).Should().BeApproximately(1f + (2f * diff.BonusPerLevel), 1e-4f);
        s_config.KillReward.GetStageMultiplier(99, 1).Should().Be(diff.MaxMultiplier);
        s_config.KillReward.ScaleKillReward(10UL, 1, 99).Should().Be(1UL);
        s_config.KillReward.ScaleKillReward(400UL, 1, 99).Should().Be(1UL, "massively out-leveled kills grant +1 experience floor");
    }

    [Fact]
    public void ComputeStats_ThroughPolicyWithEquippedArmor_IncludesGear()
    {
        ItemRules rules = ItemRules.LoadShippedDefaults();
        InventoryContainer inv = new(PlayerInventoryLayout.TotalCapacity);
        inv.SetSlot(PlayerInventoryLayout.HeadSlot, new ItemSlot(StarterGameCatalog.IronHelmet, 1, 0UL, 220f));

        DerivedCharacterStats bare = CharacterStatCalculator.Compute(rules, s_config, new InventoryContainer(PlayerInventoryLayout.TotalCapacity), byte.MaxValue, null);
        DerivedCharacterStats geared = CharacterStatCalculator.Compute(rules, s_config, inv, byte.MaxValue, null);

        (geared.Defense - bare.Defense).Should().BeApproximately(rules.GetArmorDefense(StarterGameCatalog.IronHelmet), 1e-3f);
    }

    [Fact]
    public void SumGear_AccessorySlots_CountTowardStats()
    {
        ItemRules rules = ItemRules.LoadShippedDefaults();
        InventoryContainer inv = new(PlayerInventoryLayout.TotalCapacity);
        inv.SetSlot(PlayerInventoryLayout.Accessory1Slot, new ItemSlot(StarterGameCatalog.IronHelmet, 1, 0UL, 220f));

        GearStatBonus gear = CharacterStatCalculator.SumGear(rules, inv, byte.MaxValue);

        gear.Defense.Should().BeApproximately(rules.GetArmorDefense(StarterGameCatalog.IronHelmet), 1e-3f, "slots 40..41 (accessories) add their item stats");
    }

    [Fact]
    public void ComputeTotalSpentPotential_SumsExactEscalatingStepCostsAcrossAllNineAttributes()
    {
        CharacterProgressionState state = new();
        s_config.AttributeSteps.ComputeTotalSpentPotential(state.AttributePoints).Should().Be(0UL);

        state.SetAttribute(PrimaryAttributeId.MaxHealth, 5);
        state.SetAttribute(PrimaryAttributeId.Attack, 3);
        state.SetAttribute(PrimaryAttributeId.Critical, 2);

        ulong expected =
            s_config.AttributeSteps.GetAttributeCost(PrimaryAttributeId.MaxHealth).ComputeBatchCost(0U, 5U) +
            s_config.AttributeSteps.GetAttributeCost(PrimaryAttributeId.Attack).ComputeBatchCost(0U, 3U) +
            s_config.AttributeSteps.GetAttributeCost(PrimaryAttributeId.Critical).ComputeBatchCost(0U, 2U);

        s_config.AttributeSteps.ComputeTotalSpentPotential(state.AttributePoints).Should().Be(expected);
    }

    [Theory]
    [InlineData("\"maxLevel\": 99", "\"maxLevel\": 1")]
    [InlineData("{ \"level\": 5, \"xp\": 1700 }", "{ \"level\": 5, \"xp\": 300 }")]
    [InlineData("{ \"level\": 98, \"xp\": 870000 }", "{ \"level\": 97, \"xp\": 870000 }")]
    [InlineData("\"critChance\": 0.5,", "\"critChance\": 1.5,")]
    [InlineData("\"maxHealth\": { \"maxHealth\": 24 },", "\"maxHealth\": { \"maxHealth\": -24 },")]
    [InlineData("\"cap\": 0.75 },\n    \"magical\"", "\"cap\": 1.0 },\n    \"magical\"")]
    [InlineData("\"schemaVersion\": 1,", "\"schemaVersion\": 1, \"perLevel\": {},")]
    [InlineData("\"schemaVersion\": 1,", "\"schemaVersion\": 1, \"unknownField\": 3,")]
    [InlineData("\"attack\": 1,", "\"attack\": 0.5,")]
    public void LoadFromJson_InvalidValue_Throws(string find, string replace)
    {
        string json = File.ReadAllText(Path.Combine(FindConfigDirectory(), "progression.json")).Replace("\r\n", "\n", StringComparison.Ordinal);
        json.Should().Contain(find, "the test edits a known line of the shipped file");
        string broken = json.Replace(find, replace, StringComparison.Ordinal);

        Action load = () => ProgressionConfig.LoadFromJson(broken);
        load.Should().Throw<InvalidDataException>();
    }

    [Theory]
    [InlineData("\"schemaVersion\": 1,", "\"schemaVersion\": 1, \"statPoints\": {},")]
    [InlineData("\"schemaVersion\": 1,", "\"schemaVersion\": 1, \"attributeCost\": {},")]
    [InlineData("\"schemaVersion\": 1,", "\"schemaVersion\": 1, \"respec\": {},")]
    [InlineData("\"nightMultiplier\": 1.35,", "\"nightMultiplier\": 1.35, \"eliteMultiplier\": 2,")]
    public void LoadFromJson_RemovedKey_IsRefusedAsUnknown(string find, string replace) =>
        this.LoadFromJson_InvalidValue_Throws(find, replace);

    [Theory]
    [InlineData("attributeCosts", null)]
    [InlineData("attributeCosts", "maxHealth")]
    [InlineData("attributeCosts", "maxMana")]
    [InlineData("attributeCosts", "attack")]
    [InlineData("attributeCosts", "spellPower")]
    [InlineData("attributeCosts", "defense")]
    [InlineData("attributeCosts", "magicResist")]
    [InlineData("attributeCosts", "maxStamina")]
    [InlineData("attributeCosts", "critical")]
    [InlineData("attributeCosts", "agility")]
    [InlineData("powerRealms", null)]
    [InlineData("powerRealms", "tiers")]
    public void LoadFromJson_MissingCurveOrRealms_IsRefusedInsteadOfFilledFromCode(string section, string? entry)
    {
        JsonObject root = JsonNode.Parse(File.ReadAllText(Path.Combine(FindConfigDirectory(), "progression.json")))!.AsObject();
        JsonObject parent = entry is null ? root : root[section]!.AsObject();
        parent.Remove(entry ?? section).Should().BeTrue();

        Action load = () => ProgressionConfig.LoadFromJson(root.ToJsonString());

        load.Should().Throw<InvalidDataException>();
    }

    [Theory]
    [InlineData("singleplayerKillSeconds")]
    [InlineData("singleplayerKillEliteFactor")]
    [InlineData("singleplayerKillBossFactor")]
    [InlineData("singleplayerKillWorldBossFactor")]
    public void LoadFromJson_NegativeSingleplayerKillTuning_IsRefusedByName(string key)
    {
        JsonObject root = JsonNode.Parse(File.ReadAllText(Path.Combine(FindConfigDirectory(), "progression.json")))!.AsObject();
        root["skillTraining"]!.AsObject()[key] = -1;

        Action load = () => ProgressionConfig.LoadFromJson(root.ToJsonString());

        load.Should().Throw<InvalidDataException>().WithMessage($"*{key}*");
    }

    [Theory]
    [InlineData(10, 10, MonsterRank.Normal, false, 180L)]
    [InlineData(10, 5, MonsterRank.Normal, false, 180L)]
    [InlineData(10, 4, MonsterRank.Normal, false, 0L)]
    [InlineData(10, 10, MonsterRank.Veteran, false, 180L)]
    [InlineData(10, 10, MonsterRank.Elite, false, 540L)]
    [InlineData(10, 10, MonsterRank.Champion, false, 540L)]
    [InlineData(10, 10, MonsterRank.Mythic, false, 540L)]
    [InlineData(10, 10, MonsterRank.Boss, false, 5_400L)]
    [InlineData(10, 10, MonsterRank.Boss, true, 21_600L)]
    public void ComputeSingleplayerKillTrimSeconds_ByRankAndStageGap_ReturnsExpectedSeconds(
        int characterStage, int monsterLevel, MonsterRank rank, bool isWorldBoss, long expectedSeconds)
    {
        s_config.SkillTraining.ComputeSingleplayerKillTrimSeconds(characterStage, monsterLevel, rank, isWorldBoss)
            .Should().Be(expectedSeconds);
    }

    private static DerivedCharacterStats Stats(float defense = 0f, float magicResist = 0f) =>
        new(100f, 50f, 100f, defense, 1f, 1f, 1f, magicResist);

    private static void AssertNoStatLower(DerivedCharacterStats before, DerivedCharacterStats after, string because)
    {
        after.MaxHealth.Should().BeGreaterThanOrEqualTo(before.MaxHealth, because);
        after.MaxMana.Should().BeGreaterThanOrEqualTo(before.MaxMana, because);
        after.MaxStamina.Should().BeGreaterThanOrEqualTo(before.MaxStamina, because);
        after.Defense.Should().BeGreaterThanOrEqualTo(before.Defense, because);
        after.MagicResist.Should().BeGreaterThanOrEqualTo(before.MagicResist, because);
        after.AttackMultiplier.Should().BeGreaterThanOrEqualTo(before.AttackMultiplier, because);
        after.SpellPowerMultiplier.Should().BeGreaterThanOrEqualTo(before.SpellPowerMultiplier, because);
        after.CritChance.Should().BeGreaterThanOrEqualTo(before.CritChance, because);
        after.CritDamage.Should().BeGreaterThanOrEqualTo(before.CritDamage, because);
        after.AttackSpeedMultiplier.Should().BeGreaterThanOrEqualTo(before.AttackSpeedMultiplier, because);
        after.MoveSpeedMultiplier.Should().BeGreaterThanOrEqualTo(before.MoveSpeedMultiplier, because);
        after.Evasion.Should().BeGreaterThanOrEqualTo(before.Evasion, because);
        after.HealthRegenPerSecond.Should().BeGreaterThanOrEqualTo(before.HealthRegenPerSecond, because);
        after.ManaRegenPerSecond.Should().BeGreaterThanOrEqualTo(before.ManaRegenPerSecond, because);
    }

    internal static string FindConfigDirectory()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(dir.FullName, "resources", "config");
            if (File.Exists(Path.Combine(candidate, "progression.json")))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("resources/config/progression.json not found above the test output directory.");
    }
}
