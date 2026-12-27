// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Carbon.Application.World;
using Carbon.Application.World.Hosting;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Config.Documents.S2C;
using Carbon.Economy;
using Carbon.Host.Configuration;
using Carbon.Infrastructure.Persistence.Sql;
using Carbon.Infrastructure.Persistence.Sqlite;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Maps.Hydrology;
using Carbon.Infrastructure.Config;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;
using Carbon.Maps.Props.Growth;
using Carbon.Progression.Config;
using Carbon.Testing;

namespace Carbon.Host.Tests;

/// <summary>
/// ADR-014 hot reload: one reload swaps the manifest served to clients and the tables the server runs, or neither.
/// </summary>
public sealed partial class ConfigHotReloadDomainsTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"carbon-hot-reload-{Guid.NewGuid():N}");
    private readonly string _configDir;
    private readonly SqliteConnectionFactory _db;
    private readonly GameConfigStore _config;
    private readonly AuthoritativeWorld _world;

    public ConfigHotReloadDomainsTests()
    {
        _configDir = Path.Combine(_root, "config");
        _ = Directory.CreateDirectory(_configDir);
        string source = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)
            ?? throw new DirectoryNotFoundException("config folder not found next to the test assembly");
        foreach (string file in Directory.GetFiles(source, "*.json"))
        {
            File.Copy(file, Path.Combine(_configDir, Path.GetFileName(file)));
        }

        _db = new SqliteConnectionFactory($"Data Source={Path.Combine(_root, "world.db")}");
        _config = GameConfigStore.Load(_configDir);
        ServerGameConfig data = ServerGameConfig.Load(_config.Catalog);
        _world = TestWorld.Create(new TestSinks(), d => d with
        {
            ChunkDeltaStore = new SqlChunkDeltaStore(new SqliteDatabase(_db)),
            CharacterStore = new SqlCharacterStore(new SqliteDatabase(_db)),
            WorldRows = new InMemoryWorldRowsStore(characters: new SqlCharacterStore(new SqliteDatabase(_db)), chunks: new SqlChunkDeltaStore(new SqliteDatabase(_db))),
            NeedsConfig = data.Needs,
            FoodCatalog = data.Food,
            Economy = data.Economy,
            StructureCatalog = ServerGameConfig.LoadStructures(_config.Catalog),
            Creatures = ServerGameConfig.LoadCreatures(_config.Catalog),
            Progression = data.Progression,
            Entropy = TestGameplayEntropy.Create(1337UL),
        });
        ServerGameConfig.BindHotReload(_config, _world);
    }

    [Theory]
    [InlineData("WoodShelf")]
    [InlineData("CaveExit")]
    [InlineData("StoneWall")]
    public void LoadStructures_WithoutAKindThatVillagesOrCavesBuild_IsRefusedByName(string kind)
    {
        this.Edit("structures.json", json =>
        {
            JsonObject root = JsonNode.Parse(json)!.AsObject();
            JsonArray structures = root["structures"]!.AsArray();
            structures.Remove(structures.Single(s => (string?)s!["type"] == kind));
            return root.ToJsonString();
        });

        Action load = () => ServerGameConfig.LoadStructures(GameConfigStore.Load(_configDir).Catalog);

        load.Should().Throw<InvalidDataException>().WithMessage($"structures.json*{kind}*");
    }

    [Fact]
    public void Reload_ChangedProgression_SwapsTheRunningProgressionTuning()
    {
        ProgressionConfig before = _world.Progression;
        this.Edit("progression.json", json => json.Replace("\"graceLevels\": 5,", "\"graceLevels\": 7,", StringComparison.Ordinal));

        ConfigReloadOutcome result = _config.Reload().Outcome;

        result.Changed.Should().BeEquivalentTo("progression");
        _world.Progression.Should().NotBeSameAs(before);
        _world.Progression.Experience.Kill.LevelDifference.GraceLevels.Should().Be(7, "clients and the server switch progression tables together");
    }

    [Fact]
    public void Reload_InvalidProgression_RejectsReloadAndKeepsTuning()
    {
        ProgressionConfig before = _world.Progression;
        uint manifestBefore = _config.ManifestVersion;
        this.Edit("progression.json", json => json.Replace("\"critChance\": 0.5,", "\"critChance\": 3,", StringComparison.Ordinal));

        ConfigReloadResult reload = _config.Reload();

        reload.IsTaken.Should().BeFalse();
        _world.Progression.Should().BeSameAs(before);
        _config.ManifestVersion.Should().Be(manifestBefore);
    }

    [Fact]
    public void Reload_ChangedStatusEffects_SwapsTheRunningDefinitions()
    {
        this.Edit("status_effects.json", json => json.Replace("\"moveSpeedMultiplier\": 0.6", "\"moveSpeedMultiplier\": 0.5", StringComparison.Ordinal));

        ConfigReloadOutcome result = _config.Reload().Outcome;

        result.Changed.Should().BeEquivalentTo("status_effects");
        _world.StatusEffects.TryGetByKey("slowed", out StatusEffectDefinition slowed).Should().BeTrue();
        slowed.MoveSpeedMultiplier.Should().Be(0.5f);
    }

    [Fact]
    public void Reload_StatusEffectProcOnUnknownMonster_IsRejected()
    {
        StatusEffectCatalog before = _world.StatusEffects;
        this.Edit("status_effects.json", json => json.Replace("\"monster\": \"ash_wraith\"", "\"monster\": \"giant_spider\"", StringComparison.Ordinal));

        ConfigReloadResult reload = _config.Reload();

        reload.Refusal!.Reason.Should().Match("*giant_spider*");
        _world.StatusEffects.Should().BeSameAs(before);
    }

    [Fact]
    public void Reload_ChangedWater_SwapsTheRunningSwimmingRules()
    {
        WaterRules before = _world.WaterRules;
        this.Edit("water.json", json => json.Replace("\"maxSeconds\": 30", "\"maxSeconds\": 45", StringComparison.Ordinal));

        ConfigReloadOutcome result = _config.Reload().Outcome;

        result.Changed.Should().BeEquivalentTo("water");
        _world.WaterRules.Should().NotBeSameAs(before);
        _world.WaterRules.MaxOxygenSeconds.Should().Be(45f, "clients and the server switch water rules together");
    }

    [Fact]
    public void Reload_WaterDrowningEffectUnknown_IsRejected()
    {
        WaterRules before = _world.WaterRules;
        this.Edit("water.json", json => json.Replace("\"drowningEffect\": \"drowning\"", "\"drowningEffect\": \"suffocating\"", StringComparison.Ordinal));

        ConfigReloadResult reload = _config.Reload();

        reload.Refusal!.Reason.Should().Match("*suffocating*");
        _world.WaterRules.Should().BeSameAs(before);
    }

    [Fact]
    public void Reload_ChangedProps_SwapsTheRunningRegrowthRules()
    {
        PropRegrowthRules before = _world.PropRegrowth;
        this.Edit("props.json", json => json.Replace("\"unseenWithinTiles\": 64", "\"unseenWithinTiles\": 80", StringComparison.Ordinal));

        ConfigReloadOutcome result = _config.Reload().Outcome;

        result.Changed.Should().BeEquivalentTo("props");
        _world.PropRegrowth.Should().NotBeSameAs(before);
        _world.PropRegrowth.UnseenWithinTiles.Should().Be(80, "a props.json edit applies without a restart (ADR-040 D4)");
    }

    [Fact]
    public void Reload_PropsGivesOreARegrowthDelay_IsRejected()
    {
        PropRegrowthRules before = _world.PropRegrowth;
        this.Edit("props.json", json => json.Replace("\"bush\": 600", "\"bush\": 600, \"ironVein\": 600", StringComparison.Ordinal));

        ConfigReloadResult reload = _config.Reload();

        reload.Refusal!.Reason.Should().Match("*ironVein*");
        _world.PropRegrowth.Should().BeSameAs(before);
    }

    [Fact]
    public void Reload_ChangedItemsAndNeeds_SwapsManifestAndRunningTablesTogether()
    {
        Dictionary<string, object?> tablesBefore = this.HeldTables();
        ItemCatalog itemsBefore = _world.Features.Tables.Items!;
        ulong itemsHashBefore = this.HashOf("items");
        uint manifestBefore = _config.ManifestVersion;
        ItemCatalogEntry first = itemsBefore.All[0];
        float foodMaxBefore = _world.NeedsConfig.FoodMax;
        int raisedFor = 0;
        _config.ManifestChanged += _ =>
        {
            // When clients are told, the server is already running the new tables.
            _world.Features.Tables.Items!.TryGet(first.Id, out ItemCatalogEntry? live).Should().BeTrue();
            live!.Name.Should().Be("Hot Reloaded Name");
            raisedFor++;
        };

        this.Edit("items.json", json => json.Replace($"\"name\": \"{first.Name}\"", "\"name\": \"Hot Reloaded Name\"", StringComparison.Ordinal));
        this.Edit("needs.json", json => FoodMaxPattern().Replace(json, $"\"foodMax\": {foodMaxBefore + 50f}"));
        ConfigReloadOutcome result = _config.Reload().Outcome;

        result.Changed.Should().BeEquivalentTo("items", "needs");
        raisedFor.Should().Be(1);
        _config.ManifestVersion.Should().Be(manifestBefore + 1);
        this.HashOf("items").Should().NotBe(itemsHashBefore);
        using ConfigManifestChangedEvent manifest = _config.CreateManifest();
        manifest.ManifestVersion.Should().Be(_config.ManifestVersion);
        manifest.Documents.Single(static d => d.Name == "items").ContentHash.Should().Be(this.HashOf("items"));

        this.ShouldHoldTablesOfANewLoad(tablesBefore);
        _world.Features.Tables.Items!.TryGet(first.Id, out ItemCatalogEntry? swapped).Should().BeTrue();
        swapped!.Name.Should().Be("Hot Reloaded Name");
        _world.ItemRules.Items.GetRequired(first.Id).DisplayName.Should().Be("Hot Reloaded Name", "item stats and recipes swap with the economy");
        _world.NeedsConfig.FoodMax.Should().Be(foodMaxBefore + 50f);
        _world.FoodCatalog.Count.Should().BeGreaterThan(0);
    }

    [Fact]
    public void Reload_SemanticallyInvalidDocument_RejectsWholeReloadAndKeepsManifestAndTables()
    {
        Dictionary<string, object?> tablesBefore = this.HeldTables();
        ItemCatalog itemsBefore = _world.Features.Tables.Items!;
        uint manifestBefore = _config.ManifestVersion;
        ulong itemsHashBefore = this.HashOf("items");
        bool raised = false;
        _config.ManifestChanged += _ => raised = true;

        // Valid JSON (passes canonicalization), but two items share an id: the economy loader rejects it.
        ItemCatalogEntry first = itemsBefore.All[0];
        ItemCatalogEntry second = itemsBefore.All[1];
        this.Edit("items.json", json => json.Replace($"\"id\": {second.Id},", $"\"id\": {first.Id},", StringComparison.Ordinal));
        this.Edit("needs.json", json => json + " ");

        ConfigReloadResult reload = _config.Reload();

        reload.IsTaken.Should().BeFalse();
        raised.Should().BeFalse();
        _config.ManifestVersion.Should().Be(manifestBefore);
        this.HashOf("items").Should().Be(itemsHashBefore);
        this.ShouldStillHold(tablesBefore);
    }

    [Theory]
    [InlineData("structures")]
    [InlineData("monsters")]
    [InlineData("spawning")]
    public void Reload_RestartRequiredDocumentChanged_IsRejectedAndSwapsNothing(string document)
    {
        uint manifestBefore = _config.ManifestVersion;
        Dictionary<string, object?> tablesBefore = this.HeldTables();
        this.Edit($"{document}.json", json => json.Insert(json.IndexOf('{', StringComparison.Ordinal) + 1, "\"_note\": \"edited\","));
        this.Edit("items.json", json => json.Replace("\"name\": \"", "\"name\": \"X", StringComparison.Ordinal));

        ConfigReloadResult reload = _config.Reload();

        reload.Refusal!.Reason.Should().Match($"*{document}*restart*");
        _config.ManifestVersion.Should().Be(manifestBefore);
        this.ShouldStillHold(tablesBefore);
    }

    [Fact]
    public void Reload_DocumentBuiltIntoTheGameChanged_AsksForANewBuild()
    {
        this.Edit("village_buildings.json", json => json.Insert(json.IndexOf('{', StringComparison.Ordinal) + 1, "\"_note\": \"edited\","));

        ConfigReloadResult reload = _config.Reload();

        reload.Refusal!.Reason.Should().Contain("village_buildings").And.Contain("new build").And.NotContain("restart");
    }

    // By reflection, so a table added later is held too.
    private Dictionary<string, object?> HeldTables() =>
        typeof(WorldTables).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .ToDictionary(table => table.Name, table => table.GetValue(_world.Features.Tables), StringComparer.Ordinal);

    // A refused reload swaps no domain, even those whose documents were valid.
    private void ShouldStillHold(Dictionary<string, object?> before)
    {
        foreach ((string name, object? now) in this.HeldTables())
        {
            if (now is ValueType)
            {
                now.Should().Be(before[name], "{0} stays", name);
            }
            else
            {
                now.Should().BeSameAs(before[name], "{0} stays", name);
            }
        }
    }

    // A number may well be the same in the new load; a table object never is.
    private void ShouldHoldTablesOfANewLoad(Dictionary<string, object?> before)
    {
        foreach ((string name, object? now) in this.HeldTables())
        {
            now.Should().NotBeNull("{0} is loaded from the shipped config", name);
            if (now is not ValueType)
            {
                now.Should().NotBeSameAs(before[name], "{0} comes from the new load", name);
            }
        }
    }

    public void Dispose()
    {
        _db.Dispose();
        SqliteConnection.ClearAllPools();
        Directory.Delete(_root, recursive: true);
    }

    [GeneratedRegex("\"foodMax\"\\s*:\\s*[0-9.]+")]
    private static partial Regex FoodMaxPattern();

    private ulong HashOf(string name) => _config.Entries.Single(e => e.Name == name).ContentHash;

    private void Edit(string fileName, Func<string, string> change)
    {
        string path = Path.Combine(_configDir, fileName);
        string before = File.ReadAllText(path, Encoding.UTF8);
        string after = change(before);
        after.Should().NotBe(before, $"the test edit must change {fileName}");
        File.WriteAllText(path, after, new UTF8Encoding(false));
    }
}
