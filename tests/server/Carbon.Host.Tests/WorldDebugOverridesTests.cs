// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Abstractions.Configuration;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Hosting.Composition.Steps;
using Carbon.Host.Launch.Parsing;
using Carbon.Hosting.Lifecycle;
using Carbon.Maps.Biomes;
using Carbon.Maps.Generators;
using Carbon.Maps.Worlds;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
#if DEBUG
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Carbon.Economy;
using Carbon.Hosting.Composition.Accounts;
using Carbon.Hosting.Configuration;
#endif

namespace Carbon.Host.Tests;

public sealed class WorldDebugOverridesTests
{
    private static WorldDebugOverrides Read(Func<string, string?> env) => DebugVariables.Read(new VariableReader(env));

    [Fact]
    public void ReadDebugOverrides_NoVariables_IsInactive()
    {
        WorldDebugOverrides overrides = Read(_ => null);

        overrides.IsActive.Should().BeFalse();
    }

#if DEBUG
    [Fact]
    public void ReadDebugOverrides_DebugBuild_ParsesSpawnAndHour()
    {
        Dictionary<string, string> env = new()
        {
            ["CARBON_DEBUG_SPAWN_TILE"] = "12,-7",
            ["CARBON_DEBUG_SPAWN_BIOME"] = "DuneDesert",
            ["CARBON_DEBUG_SPAWN_OFFSET"] = "3,4",
            ["CARBON_DEBUG_START_HOUR"] = "23.5",
            ["CARBON_DEBUG_START_LEVEL"] = "25",
            ["CARBON_DEBUG_FORGE_KIT"] = "1",
        };

        WorldDebugOverrides overrides = Read(k => env.GetValueOrDefault(k));

        overrides.SpawnTile.Should().Be((12, -7));
        overrides.SpawnBiome.Should().Be("DuneDesert");
        overrides.SpawnOffset.Should().Be((3, 4));
        overrides.StartHour.Should().Be(23.5f);
        overrides.StartLevel.Should().Be(25);
        overrides.UseForgeKit.Should().BeTrue();
    }

    [Fact]
    public void ReadDebugOverrides_StarterItems_ParsesIdQuantityAndLevel()
    {
        Dictionary<string, string> env = new() { ["CARBON_DEBUG_STARTER_ITEMS"] = "3+10, 4x40,, 18x1+7" };

        WorldDebugOverrides overrides = Read(k => env.GetValueOrDefault(k));

        overrides.StarterItems.Should().Equal(
            new DebugStarterItem(3, 1, 10),
            new DebugStarterItem(4, 40, 0),
            new DebugStarterItem(18, 1, 7));
        overrides.IsActive.Should().BeTrue();
    }

    [Theory]
    [InlineData("CARBON_DEBUG_SPAWN_TILE", "12;7", "12;7")]
    [InlineData("CARBON_DEBUG_SPAWN_OFFSET", "3", "3")]
    [InlineData("CARBON_DEBUG_START_HOUR", "24", "24")]
    [InlineData("CARBON_DEBUG_START_HOUR", "noon", "noon")]
    [InlineData("CARBON_DEBUG_START_LEVEL", "0", "0")]
    [InlineData("CARBON_DEBUG_START_LEVEL", "max", "max")]
    [InlineData("CARBON_DEBUG_ARMOR_FX", "11:0", "11:0")]
    [InlineData("CARBON_DEBUG_ARMOR_FX", "1:5", "1:5")]
    [InlineData("CARBON_DEBUG_ARMOR_FX", "1:2:3", "1:2:3")]
    [InlineData("CARBON_DEBUG_FORGE_KIT", "yes", "yes")]
    [InlineData("CARBON_DEBUG_PETS", "on", "on")]
    [InlineData("CARBON_DEBUG_TREE_STAGES", "2", "2")]
    [InlineData("CARBON_DEBUG_PLANTED_GROVE", "y", "y")]
    [InlineData("CARBON_DEBUG_FARM", "x", "x")]
    [InlineData("CARBON_DEBUG_FURNACE", "lit", "lit")]
    [InlineData("CARBON_DEBUG_WORN_GEAR", "60,101", "60,101")]
    [InlineData("CARBON_DEBUG_WORN_GEAR", ",", ",")]
    [InlineData("CARBON_DEBUG_STARTER_ITEMS", "3,nope", "nope")]
    [InlineData("CARBON_DEBUG_STARTER_ITEMS", "3+11", "3+11")]
    [InlineData("CARBON_DEBUG_STARTER_ITEMS", "5x0", "5x0")]
    [InlineData("CARBON_DEBUG_SEASON", "teet", "teet")]
    [InlineData("CARBON_DEBUG_RIFT_CLEAR", "5", "5")]
    [InlineData("CARBON_DEBUG_WORN_GEAR", "yes", "yes")]
    public void ReadDebugOverrides_AWrongValue_RefusesTheStartNamingTheVariable(string variable, string value, string stood)
    {
        Action read = () => Read(name => name == variable ? value : null);

        read.Should().Throw<InvalidOperationException>().WithMessage($"{variable} must be *'{stood}'*");
    }

    [Theory]
    [InlineData("CARBON_DEBUG_FORGE_KIT", "TRUE", true)]
    [InlineData("CARBON_DEBUG_FORGE_KIT", "false", false)]
    public void ReadDebugOverrides_ASwitch_TakesTheFourWords(string variable, string value, bool expected) =>
        Read(name => name == variable ? value : null).UseForgeKit.Should().Be(expected);

    [Theory]
    [InlineData("CARBON_DEBUG_SPAWN_POI", " RiverVillage:Smithy ", "SpawnPoi", "RiverVillage:Smithy")]
    [InlineData("CARBON_DEBUG_SPAWN_WORLD", "skyhaven", "SpawnWorld", "skyhaven")]
    [InlineData("CARBON_DEBUG_PETS", "1", "Pets", "True")]
    [InlineData("CARBON_DEBUG_WORN_GEAR", "1", "WornGear", "True:")]
    [InlineData("CARBON_DEBUG_WORN_GEAR", "60,20,8", "WornGear", "False:60,20,8")]
    [InlineData("CARBON_DEBUG_ARMOR_FX", "10:3", "ArmorFx", "10:3")]
    [InlineData("CARBON_DEBUG_ARMOR_FX", "2", "ArmorFx", "2:0")]
    [InlineData("CARBON_DEBUG_STATUS_EFFECTS", " v1;poisoned:110000:2:2 ", "StatusEffects", "v1;poisoned:110000:2:2")]
    [InlineData("CARBON_DEBUG_TREE_STAGES", "1", "TreeStages", "True")]
    [InlineData("CARBON_DEBUG_PLANTED_GROVE", "1", "PlantedGrove", "True")]
    [InlineData("CARBON_DEBUG_FARM", "1", "Farm", "True")]
    [InlineData("CARBON_DEBUG_FURNACE", "1", "Furnace", "True")]
    [InlineData("CARBON_DEBUG_MEETING", "1", "Meeting", "True")]
    [InlineData("CARBON_DEBUG_SEASON", "tet", "Season", "tet")]
    [InlineData("CARBON_DEBUG_RIFT_CLEAR", "4", "RiftClear", "4")]
    public void ReadDebugOverrides_SetRightly_IsTaken(string variable, string value, string setting, string expected)
    {
        WorldDebugOverrides overrides = Read(name => name == variable ? value : null);

        object? taken = setting switch
        {
            "SpawnPoi" => overrides.SpawnPoi,
            "SpawnWorld" => overrides.SpawnWorld,
            "Pets" => overrides.UsePetKit,
            "WornGear" => $"{overrides.UseWornGear}:{string.Join(',', overrides.WornGearPercents)}",
            "ArmorFx" => $"{overrides.ArmorFxLevel}:{overrides.ArmorFxLines}",
            "StatusEffects" => overrides.StatusEffects,
            "TreeStages" => overrides.UseTreeStages,
            "PlantedGrove" => overrides.UsePlantedGrove,
            "Farm" => overrides.UseFarmField,
            "Furnace" => overrides.UseFurnace,
            "Meeting" => overrides.UseMeeting,
            "Season" => overrides.Season,
            "RiftClear" => overrides.RiftClearRooms,
            _ => throw new ArgumentOutOfRangeException(nameof(setting), setting, "unknown setting"),
        };
        $"{taken}".Should().Be(expected);
    }

    [Theory]
    [InlineData("scenarios.txt")]
    [InlineData("smoke_scenes.txt")]
    public void ReadDebugOverrides_EveryScenarioOfTheScreenshotTool_IsUnderstood(string file)
    {
        ServerGameConfig content = ServerGameConfig.Load(
            GameConfigStore.Load(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!, ContentStep.ServerOnlyDocuments).Catalog);
        foreach (string line in File.ReadLines(Path.Combine(AppContext.BaseDirectory, "screenshots", file)))
        {
            string[] columns = line.Split('|');
            if (line.StartsWith('#') || columns.Length < 2)
            {
                continue;
            }

            Dictionary<string, string> env = columns[1].Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select(static word => word.Split('=', 2))
                .ToDictionary(static pair => pair[0], static pair => pair[1]);
            Action read = () => DebugContentCheck.Apply(Read(env.GetValueOrDefault), content.StatusEffects, content.Economy.ItemRules);

            read.Should().NotThrow("the scenario {0} has to start", columns[0].Trim());
        }
    }
#else
    [Fact]
    public void ReadDebugOverrides_ReleaseBuild_IgnoresVariables()
    {
        WorldDebugOverrides overrides = Read(_ => "1,1");

        overrides.IsActive.Should().BeFalse();
    }
#endif

    [Fact]
    public void ApplyDebugOverrides_SpawnBiome_MovesSpawnIntoThatBiome()
    {
        AuthoritativeWorld world = CreateWorld();

        _ = world.ApplyDebugOverrides(new WorldDebugOverrides { SpawnBiome = "AncientForest" });

        Vector2 spawn = world.DebugSpawnPosition!.Value;
        ProceduralWorldGenerator generator = new(1337UL);
        generator.SampleTile((int)MathF.Floor(spawn.X / 32f), (int)MathF.Floor(spawn.Y / 32f)).Biome.Should().Be(BiomeKind.AncientForest);
    }

    [Fact]
    public void ApplyDebugOverrides_StartHour_SetsTheHourOfTheDay()
    {
        AuthoritativeWorld world = CreateWorld();

        _ = world.ApplyDebugOverrides(new WorldDebugOverrides { StartHour = 22f });

        world.Features.Environment.ComputeTimeOfDayHours(world.CurrentTick, world.TickRate).Should().BeApproximately(22f, 0.01f);
        world.DebugSpawnPosition.Should().BeNull();
    }

    [Fact]
    public void ApplyDebugOverrides_StartLevel_RaisesEnteringCharacters()
    {
        AuthoritativeWorld world = CreateWorld();
        _ = world.ApplyDebugOverrides(new WorldDebugOverrides { StartLevel = 25 });
        CharacterRecord hero = new(Guid.NewGuid(), Guid.NewGuid(), "Shot", 1, default, 0f, 0f, 100f, 100f, 0, [], DateTimeOffset.UnixEpoch);

        EnterWorldOutcome entered = world.TryEnterWorld(5UL, hero);

        entered.Power.Should().BeGreaterThan(100UL, "screenshots of the character panel need a mid-stage character with power");
    }

    [Fact]
    public void ApplyDebugOverrides_UnknownBiome_Throws()
    {
        AuthoritativeWorld world = CreateWorld();

        Action act = () => world.ApplyDebugOverrides(new WorldDebugOverrides { SpawnBiome = "Moon" });

        act.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData("biome")]
    [InlineData("poi")]
    [InlineData("offset")]
    public void EntryWorldId_OverworldOnlyOverride_ImpliesOverworld(string kind)
    {
        WorldDebugOverrides overrides = kind switch
        {
            "biome" => new WorldDebugOverrides { SpawnBiome = "DuneDesert" },
            "poi" => new WorldDebugOverrides { SpawnPoi = "RiverVillage" },
            _ => new WorldDebugOverrides { SpawnOffset = (13, 23) },
        };

        overrides.EntryWorldId.Should().Be("overworld", "the hand-crafted starter hub has no biomes, villages or room to offset into");
    }

    [Fact]
    public void EntryWorldId_TileOrHourOnly_KeepsStarterWorld()
    {
        new WorldDebugOverrides { SpawnTile = (-19, 14), StartHour = 11f }.EntryWorldId.Should().BeNull();
        new WorldDebugOverrides { SpawnTile = (1, 2), SpawnWorld = "overworld" }.EntryWorldId.Should().Be("overworld");
    }

    [Fact]
    public void TryEnterWorld_NoOverrides_EntersStarterHub()
    {
        WorldDirectory directory = CreateDirectory();

        EnterWorldOutcome entered = directory.TryEnterWorld(7UL, CreateHero());

        entered.WorldId.Should().Be("skyhaven");
    }

    [Fact]
    public void ApplyDebugOverrides_SpawnBiome_SendsStarterCharactersToOverworldBiome()
    {
        WorldDirectory directory = CreateDirectory();

        _ = directory.ApplyDebugOverrides(new WorldDebugOverrides { SpawnBiome = "AncientForest" });
        EnterWorldOutcome entered = directory.TryEnterWorld(7UL, CreateHero());

        entered.Status.Should().Be(OpStatus.Ok);
        entered.WorldId.Should().Be("overworld");
        directory.ResolveForConnection(7UL).DebugSpawnPosition.Should().NotBeNull();
    }

    [Fact]
    public void ApplyDebugOverrides_UnknownWorld_Throws()
    {
        WorldDirectory directory = CreateDirectory();

        Action act = () => directory.ApplyDebugOverrides(new WorldDebugOverrides { SpawnWorld = "moon" });

        act.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData("moon", null, "moon")]
    [InlineData(null, "cheese", "cheese")]
    public void Start_WithOverridesNamingNothing_IsRefusedInOneSentence(string? world, string? biome, string named)
    {
        WorldDirectory directory = CreateDirectory();
        WorldDebugOverrides overrides = new() { SpawnWorld = world ?? "overworld", SpawnBiome = biome };

        Action act = () => WorldBootStep.ApplyDebugOverrides(directory, overrides);

        act.Should().Throw<RefusedStartException>().Which.Message.Should().Contain(named).And.NotContain("(Parameter");
    }

    private static CharacterRecord CreateHero() =>
        new(Guid.NewGuid(), Guid.NewGuid(), "Shot", 1, default, 0f, 0f, 100f, 100f, 0, [], DateTimeOffset.UnixEpoch, WorldId: "skyhaven");

    private static WorldDirectory CreateDirectory() => new(WorldTemplateCatalog.LoadEmbedded(), template => TestWorld.Dependencies(template, new TestSinks()) with
    {
        Logger = Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance,
    });

    private static AuthoritativeWorld CreateWorld() => TestWorld.Create(new TestSinks());
}
