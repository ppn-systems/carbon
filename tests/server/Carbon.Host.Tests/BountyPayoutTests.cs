// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;
using System.Linq;
using Carbon.Application.Bounties;
using Carbon.Contracts.Adventures.Bounties;
using Carbon.Creatures;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Spawning.Config;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Which monsters a Mythril bounty names.</summary>
public sealed class BountyPayoutTests
{
    private static readonly CreatureContent s_creatures = CreatureContent.FromJson(
        File.ReadAllText(Path.Combine(RepositoryPaths.ConfigDirectory, MonsterCompiler.FileName)),
        File.ReadAllText(Path.Combine(RepositoryPaths.ConfigDirectory, SpawningCompiler.FileName)));

    [Fact]
    public void MythrilTargets_AreTheBossesWithALairOnLand()
    {
        BountyBoardPolicy policy = BountyBoardPolicy.FromCatalogs(s_creatures.Catalog, items: null, s_creatures.Spawning);

        string[] named = [.. policy.GetTargetsForTier(BountyTier.Mythril).Select(Id)];

        named.Should().BeEquivalentTo(s_creatures.Spawning.LandBossLairs.Select(l => l.Monster), "one boss a player can reach on the surface");
        named.Should().NotContain(["storm_harpy", "crypt_warden", "abyss_leviathan"]);
        BountyTierSpec spec = BountyTierCatalog.ForSlot((int)BountyTier.Mythril);
        spec.Tier.Should().Be(BountyTier.Mythril);
        (spec.MinCount, spec.MaxCount).Should().Be((1, 1), "one kill of that boss");
    }

    [Fact]
    public void MythrilTargets_WithNoBossInReach_AreTheElitesOfThatLevel()
    {
        SpawningConfig noLairs = SpawningCompiler.LoadFromJson(File.ReadAllText(Path.Combine(RepositoryPaths.ConfigDirectory, SpawningCompiler.FileName)));
        noLairs = noLairs with { LandBossLairs = [] };

        BountyBoardPolicy policy = BountyBoardPolicy.FromCatalogs(s_creatures.Catalog, items: null, noLairs);

        policy.GetTargetsForTier(BountyTier.Mythril).Select(Id).Should().Equal(["orc_warlord"], "slime_king stops at level 20");
    }

    private static string Id(ushort archetype) =>
        s_creatures.Catalog.Definitions.ToArray().Single(d => d.ArchetypeId == archetype).Id;
}
