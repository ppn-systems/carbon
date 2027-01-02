// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using Carbon.Application.Bounties;
using Carbon.Contracts.Adventures.Bounties;
using Carbon.Creatures;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Spawning.Config;
using Carbon.Economy.Bounties;
using Carbon.Maps.Biomes;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>A bounty rank means a strength, wherever the species lives (ADR-077 D4).</summary>
public sealed class BountyRankTests
{
    private static readonly CreatureContent s_creatures = CreatureContent.FromJson(
        File.ReadAllText(Path.Combine(RepositoryPaths.ConfigDirectory, MonsterCompiler.FileName)),
        File.ReadAllText(Path.Combine(RepositoryPaths.ConfigDirectory, SpawningCompiler.FileName)));

    private static readonly BountyBoardPolicy s_policy = BountyBoardPolicy.FromCatalogs(s_creatures.Catalog, items: null, s_creatures.Spawning);

    [Theory]
    [InlineData(BountyTier.Wood, 0, 6)]
    [InlineData(BountyTier.Bronze, 0, 12)]
    [InlineData(BountyTier.Iron, 6, 20)]
    [InlineData(BountyTier.Silver, 12, 30)]
    [InlineData(BountyTier.Gold, 18, int.MaxValue)]
    [InlineData(BountyTier.Platinum, 24, int.MaxValue)]
    public void Pool_HoldsExactlyTheCommonSpeciesOfItsLevels(BountyTier tier, int lowest, int highest)
    {
        ushort[] expected = [.. s_creatures.Catalog.Definitions.ToArray()
            // The one that follows comes of itself and no board names it (ADR-231).
            .Where(d => d.Id != "gloam_stalker")
            // A species of the underworld is asked for at Platinum only, whatever level it starts at (ADR-227).
            .Where(d => d is { IsBoss: false, IsElite: false, ArchetypeId: not 0 } && (d.PreferredBiomes.Any(BiomeLand.IsDeep)
                ? tier == BountyTier.Platinum
                : d.MinLevel >= lowest && d.MinLevel <= highest))
            .Select(d => d.ArchetypeId)];

        s_policy.GetTargetsForTier(tier).Should().BeEquivalentTo(expected);
    }

    [Fact]
    public void Pool_OfMythic_HoldsEveryBoss()
    {
        ushort[] bosses = [.. s_creatures.Catalog.Definitions.ToArray().Where(d => d is { IsBoss: true, ArchetypeId: not 0 }).Select(d => d.ArchetypeId)];

        s_policy.GetTargetsForTier(BountyTier.Mythic).Should().BeEquivalentTo(bosses);
    }

    [Fact]
    public void Hunt_IsACavernContract_ExactlyWhenItsSpeciesLivesThere()
    {
        BountyService service = new(TestGameplayEntropy.Create(1UL), TestGameplayEntropy.Key(1UL), s_policy);
        BountyContractTemplate[] hunts = [.. Enumerable.Range(0, 200)
            .SelectMany(i => service.GetCharacterContracts(new Guid(i, 0, 0, new byte[8]), 1).Take((int)BountyTier.Platinum))];

        hunts.Should().Contain(t => t.ObjectiveKind == BountyObjectiveKind.KillCavernMonster);
        hunts.Should().Contain(t => t.ObjectiveKind == BountyObjectiveKind.KillOverworldMonster);
        foreach (BountyContractTemplate hunt in hunts)
        {
            MonsterDefinition species = s_creatures.Catalog.Definitions.ToArray().Single(d => d.ArchetypeId == hunt.TargetId);
            (hunt.ObjectiveKind == BountyObjectiveKind.KillCavernMonster).Should()
                .Be(species.PreferredBiomes.Contains(BiomeKind.Cavern), species.Id);
        }
    }
}
