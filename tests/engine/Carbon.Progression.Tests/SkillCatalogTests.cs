// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Inventory;
using Carbon.Data.Registry;
using System;
using System.Collections.Generic;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Skills;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Progression.Characters;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Carbon.Items.Catalog.Tools;
using Carbon.Progression.Skills;
using Carbon.Progression.Serialization;

namespace Carbon.Progression.Tests;

/// <summary>
/// Verifies race-gated active skill definitions, 5-rank evolution specs, 9-slot active bar state,
/// and binary serialization (ADR-048).
/// </summary>
public sealed class SkillCatalogTests
{
    [Fact]
    public void Skills_HasAllActiveAndPassiveSkillsAcrossSchoolsWithUnboundDefaultKeys()
    {
        SkillCatalog.Skills.All.Length.Should().Be(15);
        SkillCatalog.TotalLearnableRanks.Should().Be(105);

        int activeCount = 0;
        int passiveCount = 0;
        bool hasMelee = false;
        bool hasRanged = false;
        bool hasMagic = false;
        bool hasSurvival = false;

        foreach (SkillDefinition def in SkillCatalog.Skills.All)
        {
            def.MaxRank.Should().Be(7);
            def.DefaultKeyLabel.Should().BeEmpty("players bind optional keys explicitly in settings");
            def.AllowedRaceIds.Should().Contain(1);
            def.UnlockScrollCode.Should().NotBeEmpty("every skill has a corresponding Skill Scroll");
            if (def.IsPassive)
            {
                passiveCount++;
                def.CastLockSeconds.Should().Be(0f);
            }
            else
            {
                activeCount++;
                def.Tier1Vfx.Should().NotBe(VfxClipId.None);
                def.Tier3Vfx.Should().NotBe(VfxClipId.None);
                def.CastLockSeconds.Should().BeInRange(0.30f, 1.0f);
            }

            switch (def.School)
            {
                case SkillSchool.Melee:
                    hasMelee = true;
                    break;
                case SkillSchool.Ranged:
                    hasRanged = true;
                    break;
                case SkillSchool.Magic:
                    hasMagic = true;
                    break;
                case SkillSchool.Survival:
                    hasSurvival = true;
                    break;
                default:
                    break;
            }
        }

        activeCount.Should().Be(9);
        passiveCount.Should().Be(6);
        hasMelee.Should().BeTrue();
        hasRanged.Should().BeTrue();
        hasMagic.Should().BeTrue();
        hasSurvival.Should().BeTrue();
    }

    [Fact]
    public void CanRaceAccessSkill_HumanGatedByMinLevel_OtherRaceBlockedWithoutUnlock()
    {
        List<SkillDefinition> skills = [];
        SkillCatalog.CollectCharacterSkills(CharacterSkillMask.None, skills, raceId: 1);
        skills.Count.Should().Be(15, "Human (raceId=1) accesses all active and passive skills");

        SkillCatalog.Skills.TryGet(TestSkillIds.FlameBurstId, out SkillDefinition? flameBurst).Should().BeTrue();
        SkillCatalog.CanRaceAccessSkill(flameBurst!, raceId: 1, CharacterSkillMask.None)
            .Should().BeTrue("player level gating is retired (ADR-080)");

        SkillCatalog.CanRaceAccessSkill(flameBurst!, raceId: 99, CharacterSkillMask.None)
            .Should().BeFalse("unlisted raceId=99 cannot learn Human-only skills");

        List<SkillDefinition> otherRaceSkills = [];
        SkillCatalog.CollectCharacterSkills(CharacterSkillMask.None, otherRaceSkills, raceId: 99);
        otherRaceSkills.Should().BeEmpty();
    }

    [Fact]
    public void EvaluateRank_ScalesPowerCooldownAreaAndVisualTierAcrossRanks1To5()
    {
        SkillCatalog.Skills.TryGet(TestSkillIds.VenomVolleyId, out SkillDefinition? volley).Should().BeTrue();
        SkillSpec rank1 = volley!.EvaluateRank(1);
        SkillSpec rank3 = volley.EvaluateRank(3);
        SkillSpec rank6 = volley.EvaluateRank(6);

        rank1.VisualTier.Should().Be(1);
        rank3.VisualTier.Should().Be(2);
        rank6.VisualTier.Should().Be(3);

        rank1.AccentVfx.Should().Be(VfxClipId.None);
        rank6.AccentVfx.Should().NotBe(VfxClipId.None);

        rank6.ProjectileCount.Should().BeGreaterThan(rank3.ProjectileCount);
        rank3.ProjectileCount.Should().BeGreaterThan(rank1.ProjectileCount);
        rank6.DamageMultiplier.Should().BeGreaterThan(rank3.DamageMultiplier);
        rank3.CooldownSeconds.Should().BeLessThan(rank1.CooldownSeconds);

        SkillCatalog.Skills.TryGet(TestSkillIds.FlameBurstId, out SkillDefinition? flame).Should().BeTrue();
        SkillSpec f1 = flame!.EvaluateRank(1);
        SkillSpec f7 = flame.EvaluateRank(7);
        f7.Radius.Should().BeGreaterThan(f1.Radius);
        f7.PrimaryVfx.Should().NotBe(f1.PrimaryVfx);

        // Percentage resource costs and stamina restore scale dynamically with MaxMana / MaxStamina.
        rank6.ManaCostPercent.Should().BeGreaterThan(0f);
        rank6.ComputeManaCost(300f).Should().BeGreaterThan(rank6.ComputeManaCost(80f));

        SkillCatalog.Skills.TryGet(SkillCatalog.VitalSurgeId, out SkillDefinition? vital).Should().BeTrue();
        SkillSpec v1 = vital!.EvaluateRank(1);
        SkillSpec v7 = vital.EvaluateRank(7);
        v7.SelfHealRatio.Should().BeGreaterThan(v1.SelfHealRatio);
        v7.StaminaRestoreRatio.Should().BeGreaterThan(v1.StaminaRestoreRatio);
        v7.ComputeStaminaRestore(200f).Should().BeApproximately(200f * v7.StaminaRestoreRatio, 0.01f);
    }

    [Fact]
    public void EquippedSkillSlots_EnforcesNineSlotsDeduplicatesAndRoundTripsV2Codec()
    {
        CharacterProgressionState state = new();
        for (ushort id = 1; id <= 9; id++)
        {
            state.SetSkillRank(id, 1);
            bool assigned = state.TryAutoAssignSkill(id);
            assigned.Should().BeTrue($"all {CharacterProgressionState.MaxEquippedSkillSlots} slots hold up to 9 skills");
        }

        state.TryAutoAssignSkill(1).Should().BeFalse("already assigned skills are not duplicated");

        state.SetEquippedSkill(0, TestSkillIds.FlameBurstId);
        state.GetEquippedSkill(0).Should().Be(TestSkillIds.FlameBurstId);

        // Moving an already equipped skill into slot 0 swaps rather than leaving duplicate slots.
        state.SetEquippedSkill(0, TestSkillIds.ArcaneNovaId);
        state.GetEquippedSkill(0).Should().Be(TestSkillIds.ArcaneNovaId);
        state.GetEquippedSkill(1).Should().Be(TestSkillIds.FlameBurstId);

        byte[] bytes = CharacterProgressionBinaryCodec.Serialize(state);
        CharacterProgressionState restored = new();
        CharacterProgressionBinaryCodec.TryDeserializeInto(bytes, restored).Should().BeTrue();

        Span<ushort> restoredSlots = stackalloc ushort[CharacterProgressionState.MaxEquippedSkillSlots];
        restored.CopyEquippedSkills(restoredSlots);
        restoredSlots[0].Should().Be(TestSkillIds.ArcaneNovaId);
        restoredSlots[1].Should().Be(TestSkillIds.FlameBurstId);
        restoredSlots[8].Should().Be(TestSkillIds.IronAegisId);
    }

    [Fact]
    public void SkillScrollItems_MatchAllActiveCatalogSkills()
    {
        ItemCatalog items = ItemRules.LoadShippedDefaults().ItemCatalog;
        foreach (SkillDefinition def in SkillCatalog.Skills.All)
        {
            def.UnlockScrollCode.Should().NotBeNullOrWhiteSpace();
            items.TryGetByCode(def.UnlockScrollCode, out ItemCatalogEntry? entry).Should().BeTrue();
            entry!.UnlocksSkillId.Should().Be(def.Id);
            entry.Category.Should().Be(ItemCategory.Consumable);
            entry.MaxStack.Should().Be(999);
        }
    }

    [Fact]
    public void RebalancedCooldowns_PreventSpamAndPermanentBuffUptimeAtMaxRank()
    {
        foreach (SkillDefinition def in SkillCatalog.Skills.All)
        {
            if (def.IsPassive)
            {
                continue;
            }

            SkillSpec r1 = def.EvaluateRank(1);
            SkillSpec r5 = def.EvaluateRank(def.MaxRank);
            r5.CooldownSeconds.Should().BeLessThanOrEqualTo(r1.CooldownSeconds);
            r5.CooldownSeconds.Should().BeGreaterThanOrEqualTo(12.0f, $"{def.Code} must stay on tactical cooldown so weapons remain core combat");
        }

        SkillCatalog.Skills.TryGet(SkillCatalog.WhirlwindId, out SkillDefinition? whirlwind).Should().BeTrue();
        SkillCatalog.Skills.TryGet(TestSkillIds.ThunderstrikeId, out SkillDefinition? thunder).Should().BeTrue();
        thunder!.EvaluateRank(1).CooldownSeconds.Should().BeGreaterThan(whirlwind!.EvaluateRank(1).CooldownSeconds, "stronger heavy skills scale with longer cooldowns");

        SkillCatalog.Skills.TryGet(TestSkillIds.IronAegisId, out SkillDefinition? aegis).Should().BeTrue();
        aegis!.EvaluateRank(aegis.MaxRank).CooldownSeconds.Should().BeGreaterThanOrEqualTo(36.0f, "8s Iron Aegis buff stays a tactical defensive window");

        SkillCatalog.Skills.TryGet(SkillCatalog.VitalSurgeId, out SkillDefinition? surge).Should().BeTrue();
        surge!.EvaluateRank(surge.MaxRank).CooldownSeconds.Should().BeGreaterThanOrEqualTo(30.0f);
    }

    [Fact]
    public void SkillMasteryPolicy_EvaluatesWeaponToolAndUnarmedBonuses()
    {
        ItemRules rules = ItemRules.LoadShippedDefaults();
        CharacterProgressionState state = new();
        state.SetSkillRank(SkillCatalog.UnarmedMasteryId, 5);
        state.SetSkillRank(SkillCatalog.BladeMasteryId, 5);
        state.SetSkillRank(SkillCatalog.AxeMasteryId, 5);
        state.SetSkillRank(SkillCatalog.PickaxeMasteryId, 5);
        state.SetSkillRank(SkillCatalog.ArcaneFocusId, 5);
        state.SetSkillRank(SkillCatalog.BowMasteryId, 5);

        MeleeMasteryBonus unarmed = SkillMasteryPolicy.EvaluateMelee(rules, SkillCatalog.Skills, Carbon.Items.Containers.ItemSlot.Empty, state);
        unarmed.DamageMultiplier.Should().BeApproximately(1.90f, 0.001f);
        unarmed.BonusCritChance.Should().BeApproximately(0.125f, 0.001f);

        MeleeMasteryBonus sword = SkillMasteryPolicy.EvaluateMelee(rules, SkillCatalog.Skills, new Carbon.Items.Containers.ItemSlot(StarterGameCatalog.IronSword, 1), state);
        sword.DamageMultiplier.Should().BeApproximately(1.60f, 0.001f);
        sword.BonusCritChance.Should().BeApproximately(0.125f, 0.001f);

        uint axeId = rules.ItemCatalog.ResolveId("iron_axe");
        SkillMasteryPolicy.EvaluateHarvestMultiplier(rules, new Carbon.Items.Containers.ItemSlot(axeId, 1), state, ToolTargetKind.Flora)
            .Should().BeApproximately(1.60f, 0.001f);

        uint pickId = 0;
        foreach (ItemArchetype item in rules.Items.All)
        {
            if ((item.Capabilities & ToolCapabilities.MineMineral) != 0)
            {
                pickId = item.Id;
                break;
            }
        }

        pickId.Should().NotBe(0U);
        SkillMasteryPolicy.EvaluateHarvestMultiplier(rules, new Carbon.Items.Containers.ItemSlot(pickId, 1), state, ToolTargetKind.Mineral)
            .Should().BeApproximately(1.60f, 0.001f);

        ItemArchetype? staffDef = null;
        foreach (ItemArchetype item in rules.Items.All)
        {
            if ((item.Capabilities & ToolCapabilities.MagicFocus) != 0)
            {
                staffDef = item;
                break;
            }
        }

        staffDef.Should().NotBeNull();
        RangedMasteryBonus staffBonus = SkillMasteryPolicy.EvaluateRanged(staffDef!, SkillCatalog.Skills, state);
        staffBonus.UsesSpellPower.Should().BeTrue();
        staffBonus.DamageMultiplier.Should().BeApproximately(1.70f, 0.001f);
        staffBonus.ManaCostMultiplier.Should().BeApproximately(0.70f, 0.001f);
    }

    [Fact]
    public void SkillMasteryPolicy_DamagePerRank_ComesFromTheGivenDefinitions()
    {
        ItemRules rules = ItemRules.LoadShippedDefaults();
        CharacterProgressionState state = new();
        state.SetSkillRank(SkillCatalog.UnarmedMasteryId, 4);
        SkillCatalog.Skills.TryGet(SkillCatalog.UnarmedMasteryId, out SkillDefinition? shipped).Should().BeTrue();
        DefinitionRegistry<ushort, SkillDefinition> edited = new(
            [shipped! with { DamageBonusRatioPerRank = 0.5f, BaseDamageMultiplier = 9f }]);

        SkillMasteryPolicy.EvaluateMelee(rules, edited, Carbon.Items.Containers.ItemSlot.Empty, state).DamageMultiplier
            .Should().Be(3f, "1 + 4 ranks of 0.5; a passive ignores the base multiplier");
    }

    [Theory]
    [InlineData(SkillCatalog.AxeMasteryId)]
    [InlineData(SkillCatalog.PickaxeMasteryId)]
    public void ToolMastery_ShippedConfig_GivesTenPercentCombatDamagePerRank(ushort skillId)
    {
        SkillCatalog.Skills.TryGet(skillId, out SkillDefinition? skill).Should().BeTrue();

        SkillMasteryPolicy.DamageMultiplier(skill!, 7).Should().BeApproximately(1.7f, 0.001f);
    }
}
