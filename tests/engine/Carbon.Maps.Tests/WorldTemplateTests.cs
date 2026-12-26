// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using Carbon.Maps.Worlds;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>What <c>worlds.json</c> says a world grows from, and whether the world's changes are stored (ADR-175 D1, D2).</summary>
public sealed class WorldTemplateTests
{
    [Theory]
    [InlineData("\"worldSeed\": 7,", 7UL, 7UL)]
    [InlineData("\"worldSeed\": 0,", 0UL, 0UL)]
    [InlineData("", null, 1001UL)]
    public void SeedOn_AWrittenSeedCounts_AndALeftOutOneIsTheServers(string written, ulong? own, ulong built)
    {
        WorldTemplate template = WorldTemplateCatalog.LoadFromJson(
            $$"""{ "worlds": [ { "worldId": "a", "worldKind": "Overworld", "generatorKind": "procedural", {{written}} "tileSize": 32, "frequency": 0.0008 } ] }""")
            .All[0];

        template.OwnSeed.Should().Be(own);
        template.SeedOn(1001UL).Should().Be(built);
    }

    [Theory]
    [InlineData("skyhaven", true, 50501UL)]
    [InlineData("overworld", true, null)]
    [InlineData("caverns", true, null)]
    [InlineData("tower", false, null)]
    [InlineData("rift", false, null)]
    [InlineData("warfield", false, 1337UL)]
    public void Shipped_OnlyTheTownHubsHaveASeedOfTheirOwn_AndTheArenasAndTheWarFieldKeepNothing(string worldId, bool keeps, ulong? own)
    {
        WorldTemplate template = WorldTemplateCatalog.LoadEmbedded().All.Single(world => world.WorldId == worldId);

        template.KeepsChanges.Should().Be(keeps);
        template.OwnSeed.Should().Be(own);
    }
}
