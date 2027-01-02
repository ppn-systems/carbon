// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.IO;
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
            $$"""{ "journeys": { "waystoneSeconds": 5, "recallSeconds": 5, "balloonSeconds": 2, "breakDistance": 4 }, "worlds": [ { "worldId": "a", "worldKind": "Overworld", "generatorKind": "procedural", {{written}} "tileSize": 32, "frequency": 0.0008 } ] }""")
            .All[0];

        template.OwnSeed.Should().Be(own);
        template.SeedOn(1001UL).Should().Be(built);
    }

    [Theory]
    [InlineData("", "", true)]
    [InlineData("\"worldSeed\": 7,", "\"worldSeed\": 7,", true)]
    [InlineData("\"worldSeed\": 7,", "", false)]
    [InlineData("", "\"worldSeed\": 7,", false)]
    [InlineData("\"worldSeed\": 7,", "\"worldSeed\": 8,", false)]
    public void Load_ACavernOnAnotherSeedThanTheSurface_IsRefused(string surface, string cavern, bool loads)
    {
        Action load = () => WorldTemplateCatalog.LoadFromJson(
            $$"""
            { "journeys": { "waystoneSeconds": 5, "recallSeconds": 5, "balloonSeconds": 2, "breakDistance": 4 }, "worlds": [
                { "worldId": "up", "worldKind": "Overworld", "generatorKind": "procedural", {{surface}} "tileSize": 32, "frequency": 0.0008 },
                { "worldId": "down", "worldKind": "Dungeon", "generatorKind": "cavern", {{cavern}} "tileSize": 32, "frequency": 0.0008 }
            ] }
            """);

        if (loads)
        {
            load.Should().NotThrow();
        }
        else
        {
            load.Should().Throw<InvalidDataException>().WithMessage("*'down'*'up'*");
        }
    }

    [Fact]
    public void Load_AWorldOfAnUnknownGenerator_IsRefused()
    {
        Action load = () => Load(World("up", "Overworld", "proceduall"));

        load.Should().Throw<InvalidDataException>().WithMessage("*'up'*'proceduall'*");
    }

    [Theory]
    [InlineData(0.0008, 32, true)]
    [InlineData(0.002, 32, false)]
    [InlineData(0.0008, 16, false)]
    public void Load_WorldsOfOneSeed_ShareFrequencyAndTileSize(double frequency, int tileSize, bool loads)
    {
        Action load = () => Load(
            World("up", "Overworld", "procedural"),
            World("arena", "Dungeon", "tower", frequency, tileSize));

        if (loads)
        {
            load.Should().NotThrow();
        }
        else
        {
            load.Should().Throw<InvalidDataException>().WithMessage("*'arena'*'up'*");
        }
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

    private static string World(string id, string kind, string generator, double frequency = 0.0008, int tileSize = 32) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $$"""{ "worldId": "{{id}}", "worldKind": "{{kind}}", "generatorKind": "{{generator}}", "tileSize": {{tileSize}}, "frequency": {{frequency}} }""");

    private static WorldTemplateCatalog Load(params string[] worlds) => WorldTemplateCatalog.LoadFromJson(
        $$"""{ "journeys": { "waystoneSeconds": 5, "recallSeconds": 5, "balloonSeconds": 2, "breakDistance": 4 }, "worlds": [ {{string.Join(',', worlds)}} ] }""");
}
