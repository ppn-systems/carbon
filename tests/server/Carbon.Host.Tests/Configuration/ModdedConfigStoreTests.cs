// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Carbon.Configuration.Modding;
using Carbon.Host.Configuration;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests.Configuration;

/// <summary>
/// Integration tests verifying <see cref="GameConfigStore"/> discovers, merges, and hot-reloads
/// community mod <c>config/*.json</c> overlays cleanly onto base gameplay config (ADR-069).
/// </summary>
public sealed class ModdedConfigStoreTests : IDisposable
{
    private readonly TempConfigDirectory _configDir = new();
    private readonly string _modsRoot = Path.Combine(Path.GetTempPath(), "carbon-mod-store-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        _configDir.Dispose();
        try
        {
            if (Directory.Exists(_modsRoot))
            {
                Directory.Delete(_modsRoot, recursive: true);
            }
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public void Load_AppliesCrimsonRelicsModOverlayOntoRepoResourcesConfig()
    {
        string repoRoot = FindRepoRoot();
        string baseConfigDir = Path.Combine(repoRoot, "resources", "config");
        string exampleModsDir = Path.Combine(repoRoot, "examples", "mods");

        GameConfigStore store = GameConfigStore.Load(baseConfigDir, serverOnlyDocuments: ["spawning", "loot"], modsDirectory: exampleModsDir);

        store.LoadedMods.Should().ContainSingle(m => m.Manifest.Id == "crimson_relics");
        store.Catalog.Contains("skills").Should().BeTrue();
        store.Catalog.Contains("npcs").Should().BeTrue();

        Encoding.UTF8.GetString(store.Catalog.GetUtf8("items")).Should().Contain("crimson_fang_blade");
        Encoding.UTF8.GetString(store.Catalog.GetUtf8("food")).Should().Contain("crimson_elixir");
        Encoding.UTF8.GetString(store.Catalog.GetUtf8("recipes")).Should().Contain("crimson_fang_blade");
        Encoding.UTF8.GetString(store.Catalog.GetUtf8("status_effects")).Should().Contain("crimson_frenzy");
        Encoding.UTF8.GetString(store.Catalog.GetUtf8("monsters")).Should().Contain("crimson_stalker");
        Encoding.UTF8.GetString(store.Catalog.GetUtf8("spawning")).Should().Contain("crimson_stalker");
        Encoding.UTF8.GetString(store.Catalog.GetUtf8("loot")).Should().Contain("crimson_stalker");
        Encoding.UTF8.GetString(store.Catalog.GetUtf8("skills")).Should().Contain("crimson_rend");
        Encoding.UTF8.GetString(store.Catalog.GetUtf8("npcs")).Should().NotContain("relic_scholar", "a mod cannot place a new person");
    }

    [Fact]
    public void Reload_PicksUpEditedModOverlayAndBumpsManifestVersion()
    {
        _configDir.Write("items.json", """{"version":1,"items":[{"id":1,"code":"wood_axe","baseDamage":12}]}""");
        string modDir = Path.Combine(_modsRoot, "custom_pack");
        Directory.CreateDirectory(Path.Combine(modDir, "config"));
        File.WriteAllText(Path.Combine(modDir, "mod.json"), """{"id":"custom_pack","name":"Custom","version":"1.0.0"}""");
        string overlayItemsPath = Path.Combine(modDir, "config", "items.json");
        File.WriteAllText(overlayItemsPath, """{"items":[{"id":1,"baseDamage":30}]}""");

        GameConfigStore store = GameConfigStore.Load(_configDir.Path, modsDirectory: _modsRoot);
        store.ManifestVersion.Should().Be(1u);
        Encoding.UTF8.GetString(store.Catalog.GetUtf8("items")).Should().Contain("\"baseDamage\":30");

        File.WriteAllText(overlayItemsPath, """{"items":[{"id":1,"baseDamage":45}]}""");
        ConfigManifestChange reload = store.Reload().Change;

        reload.HasChanges.Should().BeTrue();
        reload.Changed.Should().Contain("items");
        store.ManifestVersion.Should().Be(2u);
        Encoding.UTF8.GetString(store.Catalog.GetUtf8("items")).Should().Contain("\"baseDamage\":45");
    }

    [Fact]
    public void Reload_UpdatesLoadedModsWhenScriptOnlyModChangesWithoutConfigDiff()
    {
        _configDir.Write("items.json", """{"version":1,"items":[{"id":1,"code":"wood_axe","baseDamage":12}]}""");
        string repoRoot = FindRepoRoot();
        ModPack scriptOnlyMod = new(
            ModManifest.LoadFromJson("""{"id":"script_only","name":"Script Only","version":"1.0.0"}"""),
            repoRoot,
            isArchive: false,
            archivePath: null,
            configFiles: new Dictionary<string, string>(),
            artDirectory: null,
            audioDirectory: null,
            vfxDirectory: null,
            localizationDirectory: null,
            scriptFiles: ["scripts/a.script.json"]);

        MutableModSource source = new();
        GameConfigStore store = GameConfigStore.Load(_configDir.Path, modSource: source);
        store.LoadedMods.Should().BeEmpty();

        source.Current = [scriptOnlyMod];
        ConfigManifestChange reload = store.Reload().Change;
        reload.HasChanges.Should().BeFalse();
        store.LoadedMods.Should().ContainSingle(m => m.Manifest.Id == "script_only");
    }

    private sealed class MutableModSource : IModSource
    {
        public IReadOnlyList<ModPack> Current { get; set; } = [];

        public IReadOnlyList<ModPack> Discover() => this.Current;
    }

    private static string FindRepoRoot()
    {
        string dir = AppContext.BaseDirectory;
        while (!string.IsNullOrEmpty(dir))
        {
            if (Directory.Exists(Path.Combine(dir, "resources", "config")) &&
                Directory.Exists(Path.Combine(dir, "examples", "mods")))
            {
                return dir;
            }

            dir = Directory.GetParent(dir)?.FullName ?? string.Empty;
        }

        throw new DirectoryNotFoundException("Could not locate Carbon repository root.");
    }
}
