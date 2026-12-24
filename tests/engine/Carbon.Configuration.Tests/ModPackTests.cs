// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using Carbon.Configuration.Merging;
using Carbon.Configuration.Modding;
using Carbon.Configuration.Modding.Scripting;
using Carbon.Primitives.Random;
using FluentAssertions;
using Xunit;
using Carbon.Configuration.Modding.Scripting.Model;
using Carbon.Configuration.Modding.Scripting.Ports;

namespace Carbon.Configuration.Tests;

/// <summary>
/// Unit tests for Native-AOT-safe community mod discovery, ZIP/CPACK sandboxing,
/// recursive JSON overlay merging, and bounded declarative mod script execution (ADR-069).
/// </summary>
public sealed class ModPackTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), "carbon-modpack-tests-" + Guid.NewGuid().ToString("N"));

    public ModPackTests() => Directory.CreateDirectory(_tempRoot);

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempRoot))
            {
                Directory.Delete(_tempRoot, recursive: true);
            }
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public void Discover_SortsByDependencyTopologyAndLoadOrderAndHonorsModsToggleJson()
    {
        string modsDir = Path.Combine(_tempRoot, "mods");
        this.WriteUnpackedMod(modsDir, "late_pack", """
            {"id":"late_pack","name":"Late Pack","version":"1.2.0","loadOrder":50,"dependencies":["base_pack"]}
            """);
        this.WriteUnpackedMod(modsDir, "base_pack", """
            {"id":"base_pack","name":"Base Pack","version":"1.0.0","loadOrder":200}
            """);
        this.WriteUnpackedMod(modsDir, "disabled_pack", """
            {"id":"disabled_pack","name":"Disabled Pack","version":"1.0.0","loadOrder":1}
            """);

        File.WriteAllText(Path.Combine(modsDir, "mods.json"), """
            {"disabledMods":["disabled_pack"]}
            """);

        IReadOnlyList<ModPack> loaded = ModDiscovery.Discover(modsDir);
        loaded.Should().HaveCount(2);
        loaded[0].Manifest.Id.Should().Be("base_pack");
        loaded[1].Manifest.Id.Should().Be("late_pack");
    }

    [Fact]
    public void Discover_LoadsZipAndCpackArchives_AndRejectsCyclesZipSlipAndDisallowedFiles()
    {
        string modsDir = Path.Combine(_tempRoot, "archive-mods");
        Directory.CreateDirectory(modsDir);

        string cpackPath = Path.Combine(modsDir, "sky_plus.cpack");
        using (ZipArchive zip = ZipFile.Open(cpackPath, ZipArchiveMode.Create))
        {
            WriteZipEntry(zip, "mod.json", """{"id":"sky_plus","name":"Sky Plus","version":"1.0.0"}""");
            WriteZipEntry(zip, "config/items.json", """{"items":[{"id":9201,"code":"sky_feather"}]}""");
        }

        IReadOnlyList<ModPack> loaded = ModDiscovery.Discover(modsDir);
        loaded.Should().ContainSingle(m => m.Manifest.Id == "sky_plus" && m.IsArchive);
        File.Exists(Path.Combine(loaded[0].RootDirectory, "config", "items.json")).Should().BeTrue();

        // Disallowed native extension (.dll)
        string badExtDir = Path.Combine(_tempRoot, "bad-ext");
        Directory.CreateDirectory(badExtDir);
        using (ZipArchive zip = ZipFile.Open(Path.Combine(badExtDir, "evil.zip"), ZipArchiveMode.Create))
        {
            WriteZipEntry(zip, "mod.json", """{"id":"evil_mod","name":"Evil","version":"1.0.0"}""");
            WriteZipEntry(zip, "native.dll", "MZ");
        }

        Action actDisallowed = () => ModDiscovery.Discover(badExtDir);
        actDisallowed.Should().Throw<InvalidDataException>().WithMessage("*disallowed file type*");

        // Zip-slip path traversal
        string slipDir = Path.Combine(_tempRoot, "zip-slip");
        Directory.CreateDirectory(slipDir);
        using (ZipArchive zip = ZipFile.Open(Path.Combine(slipDir, "slip.zip"), ZipArchiveMode.Create))
        {
            WriteZipEntry(zip, "mod.json", """{"id":"slip_mod","name":"Slip","version":"1.0.0"}""");
            WriteZipEntry(zip, "../../escape.json", "{}");
        }

        Action actSlip = () => ModDiscovery.Discover(slipDir);
        actSlip.Should().Throw<InvalidDataException>().WithMessage("*path traversal*");

        // Cyclic dependency
        string cycleDir = Path.Combine(_tempRoot, "cycles");
        this.WriteUnpackedMod(cycleDir, "alpha", """{"id":"alpha","name":"Alpha","version":"1.0.0","dependencies":["beta"]}""");
        this.WriteUnpackedMod(cycleDir, "beta", """{"id":"beta","name":"Beta","version":"1.0.0","dependencies":["alpha"]}""");
        Action actCycle = () => ModDiscovery.Discover(cycleDir);
        actCycle.Should().Throw<InvalidDataException>().WithMessage("*Circular mod dependency*");
    }

    [Fact]
    public void DiscoverAvailable_DependentOfACycle_IsLeftOutWhereTheServerRefuses()
    {
        string mods = Path.Combine(_tempRoot, "behind-cycle");
        this.WriteUnpackedMod(mods, "alpha", """{"id":"alpha","name":"Alpha","version":"1.0.0","dependencies":["beta"]}""");
        this.WriteUnpackedMod(mods, "beta", """{"id":"beta","name":"Beta","version":"1.0.0","dependencies":["alpha"]}""");
        this.WriteUnpackedMod(mods, "gamma", """{"id":"gamma","name":"Gamma","version":"1.0.0","dependencies":["alpha"]}""");
        this.WriteUnpackedMod(mods, "sound", """{"id":"sound","name":"Sound","version":"1.0.0"}""");
        List<ModLeftOut> leftOut = [];

        IReadOnlyList<ModPack> loaded = ModDiscovery.DiscoverAvailable(mods, leftOut);

        loaded.Should().ContainSingle().Which.Manifest.Id.Should().Be("sound");
        leftOut.Should().BeEquivalentTo(
        [
            new ModLeftOut("alpha", ModLeftOutReason.DependencyCycle, "beta"),
            new ModLeftOut("beta", ModLeftOutReason.DependencyCycle, "alpha"),
            new ModLeftOut("gamma", ModLeftOutReason.DependencyCycle, "alpha"),
        ]);
        FluentActions.Invoking(() => ModDiscovery.Discover(mods)).Should().Throw<InvalidDataException>();
    }

    [Fact]
    public void ConfigJsonMerger_MergesKeyedArraysNestedSpawnsAppendRemoveAndReplace()
    {
        byte[] baseItems = Encoding.UTF8.GetBytes("""
            {"version":1,"items":[{"id":1,"code":"wood_axe","baseDamage":12},{"id":2,"code":"stone_pickaxe","baseDamage":18}]}
            """);
        byte[] overlayItems = Encoding.UTF8.GetBytes("""
            {"items":[{"id":1,"baseDamage":25},{"id":2,"$remove":true},{"id":9101,"code":"crimson_fang_blade","baseDamage":46}]}
            """);

        string mergedItems = Encoding.UTF8.GetString(ConfigJsonMerger.Merge(baseItems, overlayItems, "items"));
        mergedItems.Should().Contain("\"id\":1,\"code\":\"wood_axe\",\"baseDamage\":25");
        mergedItems.Should().NotContain("stone_pickaxe");
        mergedItems.Should().Contain("crimson_fang_blade");

        // Nested spawnTables.<entries> merge + $replace object override
        byte[] baseSpawn = Encoding.UTF8.GetBytes("""
            {"safeZoneRadius":480,"spawnTables":[{"biome":"AncientForest","entries":[{"monster":"wild_slime","weight":50}]}],"meta":{"a":1,"b":2}}
            """);
        byte[] overlaySpawn = Encoding.UTF8.GetBytes("""
            {"spawnTables":[{"biome":"AncientForest","entries":[{"monster":"wild_slime","weight":80},{"monster":"crimson_stalker","weight":20}]}],"meta":{"$replace":true,"c":3}}
            """);

        string mergedSpawn = Encoding.UTF8.GetString(ConfigJsonMerger.Merge(baseSpawn, overlaySpawn, "spawning"));
        mergedSpawn.Should().Contain("\"weight\":80");
        mergedSpawn.Should().Contain("crimson_stalker");
        mergedSpawn.Should().Contain("\"meta\":{\"c\":3}");
        mergedSpawn.Should().NotContain("\"a\":1");
    }

    [Fact]
    public void ScriptRuntime_ExecutesEventsCommandsAndEnforcesStepBudgetCap()
    {
        string modsDir = Path.Combine(_tempRoot, "scripted-mods");
        string modRoot = this.WriteUnpackedMod(modsDir, "demo_mod", """
            {"id":"demo_mod","name":"Demo","version":"1.0.0"}
            """);
        string scriptsDir = Path.Combine(modRoot, "scripts");
        Directory.CreateDirectory(scriptsDir);

        // Include 70 actions to verify the strict 64-step safety budget per trigger.
        StringBuilder manyActions = new();
        for (int i = 0; i < 70; i++)
        {
            if (i > 0)
            {
                _ = manyActions.Append(',');
            }

            _ = manyActions.Append("""{"type":"grant_gold","amount":1}""");
        }

        File.WriteAllText(Path.Combine(scriptsDir, "demo.script.json"), $$"""
            {
              "version": 1,
              "rules": [
                {
                  "id": "blood_moon_notice",
                  "event": "on_blood_moon_start",
                  "actions": [
                    { "type": "announce", "text": "The crimson tide begins!" }
                  ]
                },
                {
                  "id": "cmd_hello",
                  "event": "on_command",
                  "command": "hello",
                  "description": "/hello - Mod greeting",
                  "actions": [
                    { "type": "reply", "text": "Hello {player} in {world}!" },
                    { "type": "grant_item", "target": "crimson_core", "count": 2 }
                  ]
                },
                {
                  "id": "capped_kill",
                  "event": "on_monster_killed",
                  "condition": { "monsterId": "crimson_stalker", "minLevel": 5 },
                  "actions": [ {{manyActions}} ]
                }
              ]
            }
            """);

        IReadOnlyList<ModPack> mods = ModDiscovery.Discover(modsDir);
        ScriptRuntime runtime = ScriptRuntime.LoadFromMods(mods);
        runtime.RegisteredCommands.Should().ContainSingle(c => c.Command == "hello");

        FakeScriptContext ctx = new();
        DeterministicRandom rng = new(42UL);

        int moonSteps = runtime.ExecuteEvent(
            ScriptEventKind.OnBloodMoonStart,
            new ScriptEvent("overworld", IsNight: true, IsBloodMoon: true),
            ctx,
            ref rng);
        moonSteps.Should().Be(1);
        ctx.Announces.Should().ContainSingle(a => a == "The crimson tide begins!");

        bool cmdOk = runtime.TryExecuteCommand(
            "hello",
            new ScriptEvent("overworld", IsNight: false, IsBloodMoon: false, PlayerConnectionId: 7UL, PlayerName: "Alice"),
            ctx,
            ref rng,
            out int cmdSteps);
        cmdOk.Should().BeTrue();
        cmdSteps.Should().Be(2);
        ctx.Replies.Should().ContainSingle().Which.Should().Be((7UL, "Hello Alice in overworld!"));
        ctx.Items.Should().ContainSingle().Which.Should().Be((7UL, "crimson_core", 2));

        int killSteps = runtime.ExecuteEvent(
            ScriptEventKind.OnMonsterKilled,
            new ScriptEvent("overworld", IsNight: true, IsBloodMoon: false, PlayerConnectionId: 7UL, PlayerName: "Alice", PlayerLevel: 10, MonsterId: "crimson_stalker"),
            ctx,
            ref rng);
        killSteps.Should().Be(ScriptRuntime.MaxStepsPerEvent);

        // ExecuteEvent(OnCommand) must never trigger command-specific rules (isolation invariant).
        int leakedCmdSteps = runtime.ExecuteEvent(
            ScriptEventKind.OnCommand,
            new ScriptEvent("overworld", IsNight: false, IsBloodMoon: false, PlayerConnectionId: 7UL, PlayerName: "Alice"),
            ctx,
            ref rng);
        leakedCmdSteps.Should().Be(0);
    }

    [Fact]
    public void ConfigJsonMerger_ReplacesKeyedArrayElementWithoutLeakingMarker_AndSupportsCustomPolicy()
    {
        byte[] baseJson = Encoding.UTF8.GetBytes("""
            {"items":[{"id":1,"code":"sword","damage":10,"extra":"keep"},{"id":2,"code":"shield","armor":5}]}
            """);
        byte[] overlayJson = Encoding.UTF8.GetBytes("""
            {"items":[{"id":1,"code":"sword","damage":42,"$replace":true}]}
            """);

        string merged = Encoding.UTF8.GetString(ConfigJsonMerger.Merge(baseJson, overlayJson, "items"));
        merged.Should().Contain("\"damage\":42");
        merged.Should().NotContain("$replace");
        merged.Should().NotContain("\"extra\":\"keep\"");
        merged.Should().Contain("shield");

        // Custom IMergeKeyPolicy
        byte[] customBase = Encoding.UTF8.GetBytes("""{"custom":[{"slug":"alpha","v":1}]}""");
        byte[] customOverlay = Encoding.UTF8.GetBytes("""{"custom":[{"slug":"alpha","v":9}]}""");
        string customMerged = Encoding.UTF8.GetString(ConfigJsonMerger.Merge(customBase, customOverlay, "custom_doc", new SlugMergePolicy()));
        customMerged.Should().Contain("\"v\":9");
        customMerged.Should().NotContain("\"v\":1");
    }

    [Fact]
    public void ModDependencySorter_And_LoadFromDocuments_WorkWithoutFilesystem()
    {
        ModManifest first = ModManifest.LoadFromJson("""{"id":"core_lib","name":"Core","version":"1.0.0","loadOrder":100}""");
        ModManifest second = ModManifest.LoadFromJson("""{"id":"addon_pack","name":"Addon","version":"1.0.0","loadOrder":1,"dependencies":["core_lib"]}""");

        ModPack[] sorted = ModDependencySorter.Sort([
            new ModPack(second, "b", false, null, new Dictionary<string, string>(), null, null, null, null, []),
            new ModPack(first, "a", false, null, new Dictionary<string, string>(), null, null, null, null, []),
        ]);
        sorted.Should().HaveCount(2);
        sorted[0].Manifest.Id.Should().Be("core_lib");
        sorted[1].Manifest.Id.Should().Be("addon_pack");

        ScriptDocument doc = new()
        {
            Version = 1,
            Rules =
            [
                new ScriptRule
                {
                    Id = "r1",
                    Event = "on_player_join",
                    Actions = [new ScriptAction { Type = "grant_gold", Amount = 25 }],
                },
            ],
        };
        ScriptRuntime memRuntime = ScriptRuntime.LoadFromDocuments([("core_lib", doc, "in-memory")]);
        FakeScriptContext ctx = new();
        DeterministicRandom rng = new(11UL);
        memRuntime.ExecuteEvent(ScriptEventKind.OnPlayerJoin, new ScriptEvent("overworld", false, false, PlayerConnectionId: 1UL), ctx, ref rng).Should().Be(1);
        ctx.GoldGrants.Should().Be(25);
    }

    private sealed class SlugMergePolicy : IMergeKeyPolicy
    {
        public bool TryResolveArrayKey(string documentName, string? parentPropertyName, string? propertyName, out ArrayKeySelector selector)
        {
            if (string.Equals(propertyName, "custom", StringComparison.Ordinal))
            {
                selector = ArrayKeySelector.ByProperty("slug");
                return true;
            }

            selector = default;
            return false;
        }
    }

    private string WriteUnpackedMod(string modsDir, string folderName, string manifestJson)
    {
        string dir = Path.Combine(modsDir, folderName);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "mod.json"), manifestJson);
        return dir;
    }

    [Fact]
    public void ModDiscovery_ShouldDetectPackIconAndValidateApiCompatibility()
    {
        string modsDir = Path.Combine(_tempRoot, "icon-mods");
        string modRoot = this.WriteUnpackedMod(modsDir, "icon_pack", """
            {"id":"icon_pack","name":"Icon Pack","version":"1.0.0","carbonApiVersion":"1.0"}
            """);
        File.WriteAllBytes(Path.Combine(modRoot, ModDiscovery.PackIconFileName), [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);

        DiscoveredModEntry[] entries = ModDiscovery.DiscoverAll(modsDir);
        entries.Should().ContainSingle(e => e.Manifest.Id == "icon_pack");
        entries[0].PackIconPath.Should().Be(Path.Combine(modRoot, ModDiscovery.PackIconFileName));

        ModManifest.IsSupportedApiVersion("1.0").Should().BeTrue();
        ModManifest.IsSupportedApiVersion("2.0").Should().BeFalse();
        ModManifest.IsSupportedApiVersion(null).Should().BeFalse();
        ModArchiveExtractor.IsAllowedExtension(".png").Should().BeTrue();
        ModArchiveExtractor.IsAllowedExtension(".dll").Should().BeFalse();
    }

    private static void WriteZipEntry(ZipArchive archive, string entryName, string content)
    {
        ZipArchiveEntry entry = archive.CreateEntry(entryName);
        using Stream stream = entry.Open();
        byte[] bytes = Encoding.UTF8.GetBytes(content);
        stream.Write(bytes, 0, bytes.Length);
    }

    private sealed class FakeScriptContext : IScriptContext
    {
        public List<string> Announces { get; } = [];
        public List<(ulong ConnId, string Message)> Replies { get; } = [];
        public List<(ulong ConnId, string Code, int Count)> Items { get; } = [];
        public int GoldGrants { get; private set; }

        public void Announce(string worldId, string message) => this.Announces.Add(message);
        public void Reply(ulong playerConnectionId, string message) => this.Replies.Add((playerConnectionId, message));
        public void GrantItem(ulong playerConnectionId, string itemCode, int count) => this.Items.Add((playerConnectionId, itemCode, count));
        public void GrantGold(ulong playerConnectionId, int amount) => this.GoldGrants += amount;
        public void GrantXp(ulong playerConnectionId, int amount) { }
        public void ApplyEffect(ulong playerConnectionId, string effectKey, float durationSeconds, int level) { }
        public void SummonMonster(string worldId, ulong nearConnectionId, string monsterId, int count) { }
        public void SetWeather(string worldId, string weather) { }
        public void SetNightEvent(string worldId, string eventName) { }
    }
}
