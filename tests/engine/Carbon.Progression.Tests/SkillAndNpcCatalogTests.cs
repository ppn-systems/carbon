// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;
using Carbon.Data.Registry;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Carbon.Progression.Skills;
using Carbon.Progression.Actors;

namespace Carbon.Progression.Tests;

/// <summary>
/// Data-driven <c>skills.json</c> and <c>npcs.json</c> catalog loading and parity tests (ADR-069).
/// </summary>
public sealed class SkillAndNpcCatalogTests
{
    [Fact]
    public void SkillBookCatalog_Embedded_LoadsAll15ShippedSkillsWithDataDrivenTierHooks()
    {
        DefinitionRegistry<ushort, SkillDefinition> embedded = SkillBookCatalog.Embedded;
        embedded.All.Length.Should().Be(15);

        SkillCatalog.Skills.Should().BeSameAs(embedded);
        SkillCatalog.TotalLearnableRanks.Should().BeGreaterThan(0);

        embedded.TryGet(SkillCatalog.VitalSurgeId, out SkillDefinition? vitalSurge).Should().BeTrue();
        vitalSurge!.Tier2CleanseEffects.Should().Contain(["poisoned", "bleeding"]);
        vitalSurge.Tier3BonusEffectKey.Should().Be("war_haste");
        vitalSurge.Tier3BonusEffectLevel.Should().Be(1);

        embedded.TryGet(TestSkillIds.IronAegisId, out SkillDefinition? ironAegis).Should().BeTrue();
        ironAegis!.Tier3BonusEffectKey.Should().Be("war_haste");
        ironAegis.Tier3BonusEffectLevel.Should().Be(2);
    }

    [Fact]
    public void SkillBookCatalog_LoadFromJson_RefusesAnActiveSkillWhoseIdCannotBeSent()
    {
        static string One(int id, int effectKind) =>
            $$"""{"skills":[{"id":{{id}},"code":"far_rend","displayName":"Far Rend","effectKind":{{effectKind}}}]}""";

        System.Action above = () => SkillBookCatalog.LoadFromJson(One(110, 0));

        above.Should().Throw<InvalidDataException>().WithMessage("*far_rend*#110*at most 109*");
        SkillBookCatalog.LoadFromJson(One(109, 0)).TryGet(109, out _).Should().BeTrue();
        SkillBookCatalog.LoadFromJson(One(9101, (int)SkillEffectKind.PassiveMastery)).TryGet(9101, out _)
            .Should().BeTrue("a passive skill is never cast");
    }

    [Fact]
    public void SkillBookCatalog_LoadFromJson_ParsesCustomModSkillAndRejectsDuplicateIds()
    {
        DefinitionRegistry<ushort, SkillDefinition> custom = SkillBookCatalog.LoadFromJson("""
            {
              "version": 1,
              "skills": [
                {
                  "id": 101,
                  "code": "crimson_rend",
                  "displayName": "Crimson Rend",
                  "defaultKeyLabel": "X",
                  "summary": "Sweeping crimson cleave.",
                  "accentHex": "#EF4444",
                  "maxRank": 5,
                  "minLevel": 5,
                  "allowedRaceIds": [1, 2],
                  "procEffectKey": "bleeding",
                  "procChance": 0.65,
                  "procBaseLevel": 2
                }
              ]
            }
            """);

        custom.TryGet(101, out SkillDefinition? modSkill).Should().BeTrue();
        modSkill!.Code.Should().Be("crimson_rend");
        modSkill.ProcEffectKey.Should().Be("bleeding");

        System.Action actDup = () => SkillBookCatalog.LoadFromJson("""
            {
              "skills": [
                {"id": 1, "code": "a", "displayName": "A"},
                {"id": 1, "code": "b", "displayName": "B"}
              ]
            }
            """);
        actDup.Should().Throw<InvalidDataException>();
    }

    [Fact]
    public void NpcCatalog_Embedded_LoadsAllShippedNpcsAndSupportsModCustomNpcs()
    {
        NpcCatalog embedded = NpcCatalog.Embedded;
        embedded.All.Length.Should().Be(15);

        NpcArchetypeSpec blacksmith = NpcCatalog.Embedded.GetSpec(WorldActorCatalog.MasterBlacksmith);
        blacksmith.Capabilities.HasFlag(NpcCapabilities.ForgeArtisan).Should().BeTrue();
        blacksmith.Capabilities.HasFlag(NpcCapabilities.Trader).Should().BeTrue();

        NpcArchetypeSpec fortuneTeller = NpcCatalog.Embedded.GetSpec(WorldActorCatalog.FortuneTeller);
        fortuneTeller.Capabilities.HasFlag(NpcCapabilities.LuckyWheel).Should().BeTrue();

        NpcArchetypeSpec auctioneer = NpcCatalog.Embedded.GetSpec(WorldActorCatalog.Auctioneer);
        auctioneer.Capabilities.HasFlag(NpcCapabilities.Auction).Should().BeTrue();

        NpcArchetypeSpec towerKeeper = NpcCatalog.Embedded.GetSpec(WorldActorCatalog.TowerKeeper);
        towerKeeper.Capabilities.Should().Be(NpcCapabilities.Tower);

        NpcCatalog modded = NpcCatalog.LoadFromJson("""
            {
              "version": 1,
              "npcs": [
                {
                  "archetypeId": 9101,
                  "code": "relic_scholar",
                  "name": "Relic Scholar",
                  "level": 30,
                  "radius": 8.0,
                  "capabilities": ["Shrine", "TownGuard"]
                }
              ]
            }
            """);

        NpcArchetypeSpec scholar = modded.GetSpec(9101);
        scholar.Name.Should().Be("Relic Scholar");
        scholar.Level.Should().Be(30);
        scholar.Capabilities.Should().Be(NpcCapabilities.Shrine | NpcCapabilities.TownGuard);

        System.Action actBadCap = () => NpcCatalog.LoadFromJson("""
            {
              "npcs": [
                {"archetypeId": 999, "code": "bad", "name": "Bad", "capabilities": ["InvalidCap"]}
              ]
            }
            """);
        actBadCap.Should().Throw<InvalidDataException>();

        // Verify TryGetByCode, TryGetSpec, Count, and fail-fast numeric validation.
        modded.Count.Should().Be(1);
        modded.TryGetByCode("RELIC_SCHOLAR", out NpcArchetypeSpec byCode).Should().BeTrue();
        byCode.ArchetypeId.Should().Be(9101);
        modded.TryGetSpec(9101, out _).Should().BeTrue();
        modded.TryGetSpec(12345, out _).Should().BeFalse();

        System.Action actBadLevel = () => NpcCatalog.LoadFromJson("""
            {"npcs":[{"archetypeId": 998, "code": "bad_lvl", "name": "Bad", "level": 0}]}
            """);
        actBadLevel.Should().Throw<InvalidDataException>();
    }

    [Fact]
    public void SkillBookCatalog_RejectsNegativeSpecs_AndDefensivelyCopiesArrays()
    {
        SkillDefinitionDto dto = new()
        {
            Id = 102,
            Code = "copy_test",
            DisplayName = "Copy Test",
            AllowedRaceIds = [1, 2],
            Tier2CleanseEffects = ["bleeding"],
        };
        SkillDefinition def = dto.ToDefinition();
        dto.AllowedRaceIds[0] = 99;
        dto.Tier2CleanseEffects[0] = "mutated";
        def.AllowedRaceIds.Should().Equal(1, 2);
        def.Tier2CleanseEffects.Should().Equal("bleeding");

        System.Action actNegativeCost = () => SkillBookCatalog.LoadFromJson("""
            {"skills":[{"id":103,"code":"neg","displayName":"Neg","baseManaCost":-5}]}
            """);
        actNegativeCost.Should().Throw<InvalidDataException>();

        System.Action actBadChance = () => SkillBookCatalog.LoadFromJson("""
            {"skills":[{"id":104,"code":"chance","displayName":"Chance","procChance":1.5}]}
            """);
        actBadChance.Should().Throw<InvalidDataException>();
    }
}
