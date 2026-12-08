// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;
using Carbon.Data.Registry;
using Carbon.Items.Catalog;
using Carbon.Items.Progression;
using FluentAssertions;
using Xunit;

namespace Carbon.Items.Tests;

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

        embedded.TryGet(SkillCatalog.IronAegisId, out SkillDefinition? ironAegis).Should().BeTrue();
        ironAegis!.Tier3BonusEffectKey.Should().Be("war_haste");
        ironAegis.Tier3BonusEffectLevel.Should().Be(2);
    }

    [Fact]
    public void SkillBookCatalog_LoadFromJson_ParsesCustomModSkillAndRejectsDuplicateIds()
    {
        DefinitionRegistry<ushort, SkillDefinition> custom = SkillBookCatalog.LoadFromJson("""
            {
              "version": 1,
              "skills": [
                {
                  "id": 9101,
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

        custom.TryGet(9101, out SkillDefinition? modSkill).Should().BeTrue();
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
    public void NpcCatalog_Embedded_LoadsAll8ShippedNpcsAndSupportsModCustomNpcs()
    {
        NpcCatalog embedded = NpcCatalog.Embedded;
        embedded.All.Length.Should().Be(8);

        NpcArchetypeSpec blacksmith = WorldActorCatalog.GetNpcSpec(WorldActorCatalog.MasterBlacksmith);
        blacksmith.Capabilities.HasFlag(NpcCapabilities.ForgeArtisan).Should().BeTrue();
        blacksmith.Capabilities.HasFlag(NpcCapabilities.Trader).Should().BeTrue();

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
    }
}
