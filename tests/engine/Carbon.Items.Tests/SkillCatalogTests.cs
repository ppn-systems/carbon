// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Identity;
using Carbon.Items.Progression;
using Carbon.Items.Serialization;
using FluentAssertions;
using Xunit;

namespace Carbon.Items.Tests;

/// <summary>
/// Verifies race-gated active skill definitions, 5-rank evolution specs, 5-slot active bar state,
/// and v1/v2 binary serialization compatibility (ADR-048).
/// </summary>
public sealed class SkillCatalogTests
{
    [Fact]
    public void Skills_HasAllNineSkillsAcrossSchoolsWithUnboundDefaultKeys()
    {
        SkillCatalog.Skills.All.Length.Should().Be(9);
        SkillCatalog.TotalLearnableRanks.Should().Be(45);

        bool hasMelee = false;
        bool hasRanged = false;
        bool hasMagic = false;
        bool hasSurvival = false;

        foreach (SkillDefinition def in SkillCatalog.Skills.All)
        {
            def.MaxRank.Should().Be(5);
            def.DefaultKeyLabel.Should().BeEmpty("players bind optional keys explicitly in settings");
            def.Tier1Vfx.Should().NotBe(VfxClipId.None);
            def.Tier3Vfx.Should().NotBe(VfxClipId.None);
            def.AllowedRaceIds.Should().Contain(1);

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
        skills.Count.Should().Be(9, "Human (raceId=1) accesses all four skill schools");

        SkillCatalog.Skills.TryGet(SkillCatalog.FlameBurstId, out SkillDefinition? flameBurst).Should().BeTrue();
        SkillCatalog.CanRaceAccessSkill(flameBurst!, raceId: 1, level: 4, HeroArchetypeClass.None, CharacterTraits.None, CharacterSkillMask.None)
            .Should().BeFalse("Flame Burst requires level 5");
        SkillCatalog.CanRaceAccessSkill(flameBurst!, raceId: 1, level: 5, HeroArchetypeClass.None, CharacterTraits.None, CharacterSkillMask.None)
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
    }

    [Fact]
    public void EquippedSkillSlots_EnforcesFiveSlotsDeduplicatesAndRoundTripsV2Codec()
    {
        CharacterProgressionState state = new();
        for (ushort id = 1; id <= 6; id++)
        {
            state.SetSkillRank(id, 1);
            bool assigned = state.TryAutoAssignSkill(id);
            if (id <= CharacterProgressionState.MaxEquippedSkillSlots)
            {
                assigned.Should().BeTrue();
            }
            else
            {
                assigned.Should().BeFalse("auto-assign stops once all 5 slots are occupied");
            }
        }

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
        restoredSlots[4].Should().Be(SkillCatalog.ShadowDashId);
    }
}
