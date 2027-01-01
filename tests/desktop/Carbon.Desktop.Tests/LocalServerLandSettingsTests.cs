// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.Maps.Generators;
using FluentAssertions;
using Xunit;
using Carbon.Desktop.LocalWorlds;

namespace Carbon.Desktop.Tests;

/// <summary>The land shown ahead reads the worlds the local host will read, its mods included.</summary>
public sealed class LocalServerLandSettingsTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("carbon-land-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Below_ReadsTheWorldsBesideTheHostAndLaysTheModsOverThem()
    {
        this.Write(Path.Combine("config", "worlds.json"), Worlds(0.0008f));
        this.Write(Path.Combine("mods", "wide", "mod.json"), """{"id":"wide","name":"Wide","version":"1.0.0","carbonApiVersion":"1.0"}""");
        this.Write(
            Path.Combine("mods", "wide", "config", "worlds.json"),
            """{"worlds":[{"worldId":"below","frequency":0.002}]}""");
        PathOptions options = new(TestMachine.NewPlayerFolder(), TestMachine.FindModsFolder) { ModsDirectory = Path.Combine(_root, "mods") };

        WorldGenerationConfig settings = new LocalServerLandSettings(options, _root).Below(77UL)!;

        settings.Seed.Should().Be(77UL, "the land below names no seed of its own");
        settings.Frequency.Should().Be(0.002f);
    }

    [Fact]
    public void Below_OfALandWithASeedOfItsOwn_KeepsIt()
    {
        this.Write(Path.Combine("config", "worlds.json"), Worlds(0.0008f, "\"worldSeed\":4242,"));
        PathOptions options = new(TestMachine.NewPlayerFolder(), TestMachine.FindModsFolder) { ModsDirectory = Path.Combine(_root, "mods") };

        new LocalServerLandSettings(options, _root).Below(77UL)!.Seed.Should().Be(4242UL);
    }

    [Fact]
    public void Below_OfAFileThatCannotBeRead_ShowsNothing()
    {
        this.Write(Path.Combine("config", "worlds.json"), "{");
        PathOptions options = new(TestMachine.NewPlayerFolder(), TestMachine.FindModsFolder) { ModsDirectory = Path.Combine(_root, "mods") };

        new LocalServerLandSettings(options, _root).Below(77UL).Should().BeNull();
    }

    private static string Worlds(float frequency, string seed = "") => $$"""
        {"schemaVersion":1,
         "journeys":{"waystoneSeconds":5,"recallSeconds":5,"balloonSeconds":2,"breakDistance":4},
         "worlds":[
          {"worldId":"hub","worldKind":"TownHub","generatorKind":"skyhaven","worldSeed":1,"tileSize":32,"frequency":0.02,
           "isStarterDefault":true,"portals":[{"portalId":"down","tileX":0,"tileY":0,"targetWorldId":"below","labelKey":"k"}]},
          {"worldId":"below","worldKind":"Overworld","generatorKind":"procedural",{{seed}}"tileSize":32,
           "frequency":{{frequency.ToString(System.Globalization.CultureInfo.InvariantCulture)}},"portals":[]}
        ]}
        """;

    private void Write(string name, string text)
    {
        string path = Path.Combine(_root, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }
}
