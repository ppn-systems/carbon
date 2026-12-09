// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Identity;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Progression.Characters;
using FluentAssertions;
using Xunit;
using Carbon.Items.Catalog.Tools;
using Carbon.Progression.Skills;
using Carbon.Progression.Serialization;

namespace Carbon.Progression.Tests;

/// <summary>
/// Verifies race-gated active skill definitions, 5-rank evolution specs, 9-slot active bar state,
/// and v1/v2 binary serialization compatibility (ADR-048).
/// </summary>
public sealed class SkillCatalogTests
{
    [Fact]
    public void Skills_HasAllActiveAndPassiveSkillsAcrossSchoolsWithUnboundDefaultKeys()
    {
        SkillCatalog.Skills.All.Length.Should().Be(15);
        SkillCatalog.TotalLearnableRanks.Should().Be(75);
        CharacterProgressionPolicy.GetUpgradeCost(0, isPassive: true).Should().Be(1);

        int activeCount = 0;
        int passiveCount = 0;
        bool hasMelee = false;
        bool hasRanged = false;
        bool hasMagic = false;
        bool hasSurvival = false;

        foreach (SkillDefinition def in SkillCatalog.Skills.All)
        {
            def.MaxRank.Should().Be(5);
            def.DefaultKeyLabel.Should().BeEmpty("players bind optional keys explicitly in settings");
            def.AllowedRaceIds.Should().Contain(1);
            if (def.IsPassive)
            {
                passiveCount++;
                def.CastLockSeconds.Should().Be(0f);
                def.UnlockScrollCode.Should().BeEmpty();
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
        SkillCatalog.CollectCharacterSkills(HeroArchetypeClass.None, CharacterTraits.None, CharacterSkillMask.None, skills, raceId: 1);
        skills.Count.Should().Be(15, "Human (raceId=1) accesses all active and passive skills");

        SkillCatalog.Skills.TryGet(SkillCatalog.FlameBurstId, out SkillDefinition? flameBurst).Should().BeTrue();
        SkillCatalog.CanRaceAccessSkill(flameBurst!, raceId: 1, level: 24, HeroArchetypeClass.None, CharacterTraits.None, CharacterSkillMask.None)
            .Should().BeFalse("Flame Burst requires level 25");
        SkillCatalog.CanRaceAccessSkill(flameBurst!, raceId: 1, level: 25, HeroArchetypeClass.None, CharacterTraits.None, CharacterSkillMask.None)
            .Should().BeTrue();

        SkillCatalog.CanRaceAccessSkill(flameBurst!, raceId: 99, level: 20, HeroArchetypeClass.None, CharacterTraits.None, CharacterSkillMask.None)
            .Should().BeFalse("unlisted raceId=99 cannot learn Human-only skills");

        List<SkillDefinition> otherRaceSkills = [];
        SkillCatalog.CollectCharacterSkills(HeroArchetypeClass.None, CharacterTraits.None, CharacterSkillMask.None, otherRaceSkills, raceId: 99);
        otherRaceSkills.Should().BeEmpty();
    }

    [Fact]
    public void EvaluateRank_ScalesPowerCooldownAreaAndVisualTierAcrossRanks1To5()
    {
        SkillCatalog.Skills.TryGet(SkillCatalog.VenomVolleyId, out SkillDefinition? volley).Should().BeTrue();
        SkillSpec rank1 = volley!.EvaluateRank(1);
        SkillSpec rank3 = volley.EvaluateRank(3);
        SkillSpec rank5 = volley.EvaluateRank(5);

        rank1.VisualTier.Should().Be(1);
        rank3.VisualTier.Should().Be(2);
        rank5.VisualTier.Should().Be(3);

        rank1.AccentVfx.Should().Be(VfxClipId.None);
        rank5.AccentVfx.Should().NotBe(VfxClipId.None);

        rank5.ProjectileCount.Should().BeGreaterThan(rank3.ProjectileCount);
        rank3.ProjectileCount.Should().BeGreaterThan(rank1.ProjectileCount);
        rank5.DamageMultiplier.Should().BeGreaterThan(rank3.DamageMultiplier);
        rank3.CooldownSeconds.Should().BeLessThan(rank1.CooldownSeconds);

        SkillCatalog.Skills.TryGet(SkillCatalog.FlameBurstId, out SkillDefinition? flame).Should().BeTrue();
        SkillSpec f1 = flame!.EvaluateRank(1);
        SkillSpec f5 = flame.EvaluateRank(5);
        f5.Radius.Should().BeGreaterThan(f1.Radius);
        f5.PrimaryVfx.Should().NotBe(f1.PrimaryVfx);

        // Percentage resource costs and stamina restore scale dynamically with MaxMana / MaxStamina.
        rank5.ManaCostPercent.Should().BeGreaterThan(0f);
        rank5.ComputeManaCost(300f).Should().BeGreaterThan(rank5.ComputeManaCost(80f));

        SkillCatalog.Skills.TryGet(SkillCatalog.VitalSurgeId, out SkillDefinition? vital).Should().BeTrue();
        SkillSpec v1 = vital!.EvaluateRank(1);
        SkillSpec v5 = vital.EvaluateRank(5);
        v5.SelfHealRatio.Should().BeGreaterThan(v1.SelfHealRatio);
        v5.StaminaRestoreRatio.Should().BeGreaterThan(v1.StaminaRestoreRatio);
        v5.ComputeStaminaRestore(200f).Should().BeApproximately(200f * v5.StaminaRestoreRatio, 0.01f);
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

        state.SetEquippedSkill(0, SkillCatalog.FlameBurstId);
        state.GetEquippedSkill(0).Should().Be(SkillCatalog.FlameBurstId);

        // Moving an already equipped skill into slot 0 swaps rather than leaving duplicate slots.
        state.SetEquippedSkill(0, SkillCatalog.ArcaneNovaId);
        state.GetEquippedSkill(0).Should().Be(SkillCatalog.ArcaneNovaId);
        state.GetEquippedSkill(1).Should().Be(SkillCatalog.FlameBurstId);

        byte[] bytes = CharacterProgressionBinaryCodec.Serialize(state);
        CharacterProgressionState restored = new();
        CharacterProgressionBinaryCodec.TryDeserializeInto(bytes, restored).Should().BeTrue();

        Span<ushort> restoredSlots = stackalloc ushort[CharacterProgressionState.MaxEquippedSkillSlots];
        restored.CopyEquippedSkills(restoredSlots);
        restoredSlots[0].Should().Be(SkillCatalog.ArcaneNovaId);
        restoredSlots[1].Should().Be(SkillCatalog.FlameBurstId);
        restoredSlots[8].Should().Be(SkillCatalog.IronAegisId);
    }

    [Fact]
    public void SkillScrollItems_MatchAllActiveCatalogSkills()
    {
        ItemCatalog items = ItemRules.LoadShippedDefaults().ItemCatalog;
        foreach (SkillDefinition def in SkillCatalog.Skills.All)
        {
            if (def.IsPassive)
            {
                def.UnlockScrollCode.Should().BeEmpty();
                continue;
            }

            def.UnlockScrollCode.Should().NotBeNullOrWhiteSpace();
            items.TryGetByCode(def.UnlockScrollCode, out ItemCatalogEntry? entry).Should().BeTrue();
            entry!.UnlocksSkillId.Should().Be(def.Id);
            entry.Category.Should().Be(ItemCategory.Consumable);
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
        SkillCatalog.Skills.TryGet(SkillCatalog.ThunderstrikeId, out SkillDefinition? thunder).Should().BeTrue();
        thunder!.EvaluateRank(1).CooldownSeconds.Should().BeGreaterThan(whirlwind!.EvaluateRank(1).CooldownSeconds, "stronger heavy skills scale with longer cooldowns");

        SkillCatalog.Skills.TryGet(SkillCatalog.IronAegisId, out SkillDefinition? aegis).Should().BeTrue();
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

        MeleeMasteryBonus unarmed = SkillMasteryPolicy.EvaluateMelee(rules, Carbon.Items.Containers.ItemSlot.Empty, state);
        unarmed.DamageMultiplier.Should().BeApproximately(1.90f, 0.001f);
        unarmed.BonusCritChance.Should().BeApproximately(0.125f, 0.001f);

        MeleeMasteryBonus sword = SkillMasteryPolicy.EvaluateMelee(rules, new Carbon.Items.Containers.ItemSlot(StarterGameCatalog.IronSword, 1), state);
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
        RangedMasteryBonus staffBonus = SkillMasteryPolicy.EvaluateRanged(staffDef!, state);
        staffBonus.UsesSpellPower.Should().BeTrue();
        staffBonus.DamageMultiplier.Should().BeApproximately(1.70f, 0.001f);
        staffBonus.ManaCostMultiplier.Should().BeApproximately(0.70f, 0.001f);
    }
}
