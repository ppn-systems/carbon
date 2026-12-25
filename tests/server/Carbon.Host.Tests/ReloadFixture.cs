// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Text.Json.Nodes;
using System.Threading;
using Carbon.Application.Permissions;
using Carbon.Application.World;
using Carbon.Configuration.Modding.Scripting;
using Carbon.Economy;
using Carbon.Host.Configuration;
using Carbon.Infrastructure.Config;
using Carbon.Testing;
using NSubstitute;
using Carbon.Abstractions.World.Sinks;

namespace Carbon.Host.Tests;

/// <summary>A copy of the shipped config and one mod with a script, loaded and bound to a running world.</summary>
internal sealed class ReloadFixture : IDisposable
{
    private static readonly TimeSpan s_deadline = TimeSpan.FromSeconds(30);
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"carbon-broken-file-{Guid.NewGuid():N}");
    private readonly string _configDir;
    private readonly string _scriptPath;

    public ReloadFixture()
    {
        _configDir = Path.Combine(_root, "config");
        _ = Directory.CreateDirectory(_configDir);
        string source = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)
            ?? throw new DirectoryNotFoundException("config folder not found next to the test assembly");
        foreach (string file in Directory.GetFiles(source, "*.json"))
        {
            File.Copy(file, Path.Combine(_configDir, Path.GetFileName(file)));
        }

        string mod = Path.Combine(_root, "mods", "test_mod");
        _ = Directory.CreateDirectory(Path.Combine(mod, "scripts"));
        File.WriteAllText(Path.Combine(mod, "mod.json"), """{"id":"test_mod","name":"Test","version":"1.0.0"}""");
        _scriptPath = Path.Combine(mod, "scripts", "test.script.json");
        this.WriteScript("""{"version":1,"rules":[]}""");

        this.Config = GameConfigStore.Load(
            _configDir, Program.ServerOnlyDocuments, Path.Combine(_root, "mods"), operatorDocuments: Program.OperatorDocuments);
        ServerGameConfig data = ServerGameConfig.Load(this.Config.Catalog);
        this.World = TestWorld.Create(Substitute.For<IWorldOutboundSink>(), d => d with
        {
            NeedsConfig = data.Needs,
            FoodCatalog = data.Food,
            Economy = data.Economy,
            StructureCatalog = ServerGameConfig.LoadStructures(this.Config.Catalog),
            Creatures = ServerGameConfig.LoadCreatures(this.Config.Catalog),
            Progression = data.Progression,
            Entropy = TestGameplayEntropy.Create(1337UL),
        });
        ServerGameConfig.BindHotReload(this.Config, this.World);
        RoleCatalogLoader.BindHotReload(this.Config, this.Authorization, new ConnectionRoleTracker(this.Authorization));
        this.Config.AddModReloadStep(static mods =>
        {
            _ = ScriptRuntime.LoadFromMods(mods);
            return static () => { };
        });
    }

    public GameConfigStore Config { get; }

    public RoleCommandAuthorization Authorization { get; } = new(RoleCatalog.CreateDefault());

    public AuthoritativeWorld World { get; }

    public string ConfigDirectory => _configDir;

    public string ModsDirectory => Path.Combine(_root, "mods");

    public string PathOf(string fileName) => Path.Combine(_configDir, fileName);

    public string Read(string fileName) => File.ReadAllText(this.PathOf(fileName));

    public void Edit(string fileName, Action<JsonNode> change)
    {
        JsonNode root = JsonNode.Parse(this.Read(fileName))!;
        change(root);
        File.WriteAllText(this.PathOf(fileName), root.ToJsonString());
    }

    public void WriteScript(string json) => File.WriteAllText(_scriptPath, json);

    public void WriteOverlay(string fileName, string json)
    {
        string directory = Path.Combine(_root, "mods", "test_mod", "config");
        _ = Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, fileName), json);
    }

    public static void WaitUntil(Func<bool> condition, string what)
    {
        if (!SpinWait.SpinUntil(condition, s_deadline))
        {
            throw new TimeoutException($"Waited {s_deadline} and it did not happen: {what}.");
        }
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);
}
