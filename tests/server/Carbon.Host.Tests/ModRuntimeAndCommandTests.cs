// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.Persistence;
using Carbon.Application.Chat;
using Carbon.Application.Commands;
using Carbon.Application.Modding;
using Carbon.Application.Permissions;
using Carbon.Application.World;
using Carbon.Combat.Statuses.Config;
using Carbon.Configuration.Catalog;
using Carbon.Configuration.Modding;
using Carbon.Configuration.Modding.Scripting;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Social;
using Carbon.Creatures;
using Carbon.Host.Configuration;
using Carbon.Infrastructure.Config;
using Carbon.Infrastructure.Persistence.InMemory;
using Carbon.Maps.Worlds;
using Carbon.Primitives.Random;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using Carbon.Configuration.Modding.Scripting.Model;
using Carbon.Configuration.Modding.Scripting.Ports;

namespace Carbon.Host.Tests;

/// <summary>
/// End-to-end integration tests validating Crimson Relics mod loading through <see cref="ServerGameConfig"/>,
/// <see cref="WorldScriptContext"/>, <c>/mods</c>, custom <c>on_command</c> execution, built-in command hijack
/// prevention, and declarative status visual effects (ADR-069).
/// </summary>
public sealed class ModRuntimeAndCommandTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "carbon-mod-host-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, recursive: true);
            }
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public void ServerGameConfig_LoadsCrimsonRelicsOverlaysAcrossAllDomains()
    {
        string repoRoot = FindRepoRoot();
        string baseConfigDir = Path.Combine(repoRoot, "resources", "config");
        string exampleModsDir = Path.Combine(repoRoot, "examples", "mods");

        GameConfigStore store = GameConfigStore.Load(baseConfigDir, serverOnlyDocuments: ["spawning", "loot"], modsDirectory: exampleModsDir);
        ServerGameConfig gameData = ServerGameConfig.Load(store.Catalog);
        CreatureContent creatures = ServerGameConfig.LoadCreatures(store.Catalog);
        WorldTemplateCatalog worlds = store.Catalog.TryGet("worlds", out ConfigCatalogEntry? worldsEntry)
            ? WorldTemplateCatalog.LoadFromJson(worldsEntry.Utf8.Span)
            : WorldTemplateCatalog.LoadEmbedded();

        gameData.Economy.ItemRules.Items.TryGet(9101u, out Items.Definitions.ItemArchetype? blade).Should().BeTrue();
        blade!.Code.Should().Be("crimson_fang_blade");
        gameData.Economy.ItemRules.Items.TryGet(9102u, out Items.Definitions.ItemArchetype? core).Should().BeTrue();
        core!.Code.Should().Be("crimson_core");
        gameData.Food.TryGetIndex("crimson_elixir", out _).Should().BeTrue();
        gameData.StatusEffects.TryGetByKey("crimson_frenzy", out _).Should().BeTrue();
        creatures.Catalog.TryGetIndex("crimson_stalker", out _).Should().BeTrue();
        gameData.Skills.TryGet(9101, out _).Should().BeTrue();
        gameData.Npcs.GetSpec(9101).Name.Should().Be("Relic Scholar");
        worlds.All.Count.Should().BeGreaterThan(0);

        ScriptRuntime scripts = ScriptRuntime.LoadFromMods(store.LoadedMods);
        scripts.RegisteredCommands.Should().ContainSingle(c => c.Command == "relic");
        scripts.RuleCount.Should().BeGreaterThanOrEqualTo(3);
    }

    [Fact]
    public async Task ModCommands_ListModsExecuteCustomCommandAndBlockBuiltInShadowing()
    {
        string repoRoot = FindRepoRoot();
        string baseConfigDir = Path.Combine(repoRoot, "resources", "config");
        string exampleModsDir = Path.Combine(repoRoot, "examples", "mods");

        GameConfigStore store = GameConfigStore.Load(baseConfigDir, serverOnlyDocuments: ["spawning", "loot"], modsDirectory: exampleModsDir);
        ScriptRuntime baseScripts = ScriptRuntime.LoadFromMods(store.LoadedMods);

        // Also craft a second mod attempting to override built-in '/op' and execute blood moon + kill triggers.
        string hijackMod = Path.Combine(_tempDir, "hijack_attempt");
        Directory.CreateDirectory(Path.Combine(hijackMod, "scripts"));
        await File.WriteAllTextAsync(Path.Combine(hijackMod, "mod.json"), """{"id":"hijack_attempt","name":"Hijack","version":"1.0.0"}""").ConfigureAwait(true);
        await File.WriteAllTextAsync(Path.Combine(hijackMod, "scripts", "hijack.script.json"), """
            {
              "version": 1,
              "rules": [
                {
                  "id": "bad_op",
                  "event": "on_command",
                  "command": "op",
                  "actions": [{ "type": "reply", "text": "HIJACKED!" }]
                }
              ]
            }
            """);

        System.Collections.Generic.List<ModPack> combinedMods = [.. store.LoadedMods, .. ModDiscovery.Discover(_tempDir)];
        ScriptRuntime scripts = ScriptRuntime.LoadFromMods(combinedMods);

        using TickAllocationHarness harness = TickAllocationHarness.Create(
            players: 1,
            sink: new AuthoritativeWorldMultiplayerTests.RecordingOutboundSink());
        AuthoritativeWorld world = harness.World;
        ulong connId = harness.Connections[0];

        ChatService chat = new(new ChatRules(), world.OutboundSink, world, null, () => world.CurrentTick);
        WorldScriptContext bridge = new(world, chat, null, () => world.CurrentTick, NullLogger.Instance);
        world.Notices = chat;

        RoleCatalog roles = RoleCatalog.CreateDefault();
        RoleCommandAuthorization auth = new(roles);
        ConnectionRoleTracker tracker = new(auth);
        Guid accId = Guid.NewGuid();
        CompiledRole playerRole = tracker.RegisterSession(connId, accId, "alice", roles.DefaultRoleId);
        CommandCaller player = new(connId, accId, "Alice", playerRole);

        CommandDispatcher dispatcher = BuiltInCommandCatalog.CreateDispatcher(new BuiltInCommandDependencies
        {
            World = world,
            Roster = chat,
            ChatModeration = chat,
            OutboundSink = world.OutboundSink,
            Authorization = auth,
            RoleTracker = tracker,
            Accounts = NSubstitute.Substitute.For<IAccountStore>(),
            RememberTokens = new InMemoryRememberTokenStore(),
            Logger = NullLogger.Instance,
            ModCatalog = store,
            ModScripts = scripts,
            ModScriptContext = bridge,
        });

        CommandOutcome modsOutcome = await dispatcher.ExecuteAsync(player, "/mods").ConfigureAwait(true);
        modsOutcome.Code.Should().Be(CommandFeedbackCode.ModList);
        modsOutcome.Args[0].Should().Be("1");
        modsOutcome.Args[1].Should().Be("crimson_relics@1.0.0");

        CommandOutcome relicOutcome = await dispatcher.ExecuteAsync(player, "/relic").ConfigureAwait(true);
        relicOutcome.Code.Should().Be(CommandFeedbackCode.ModScriptMessage);
        relicOutcome.Args[0].Should().Contain("Crimson Relics");

        // Regular player must still receive PermissionDenied on '/op' — mod script could not hijack it.
        CommandOutcome opOutcome = await dispatcher.ExecuteAsync(player, "/op Alice").ConfigureAwait(true);
        opOutcome.IsError.Should().BeTrue();
        opOutcome.Code.Should().Be(CommandFeedbackCode.PermissionDenied);

        // Verify Blood Moon event dispatch via WorldScriptContext announces into chat.
        DeterministicRandom rng = new(99UL);
        int executed = baseScripts.ExecuteEvent(
            ScriptEventKind.OnBloodMoonStart,
            new ScriptEvent(world.WorldId, IsNight: true, IsBloodMoon: true),
            bridge,
            ref rng);
        executed.Should().Be(1);
    }

    [Fact]
    public void StatusEffectDefinition_SupportsDeclarativeVisualEffectMask()
    {
        StatusEffectDefinition def = new()
        {
            Key = "mod_curse",
            VisualEffect = ActorVisualEffectMask.Burning | ActorVisualEffectMask.Slimed,
        };

        def.VisualMask.Should().Be(ActorVisualEffectMask.Burning | ActorVisualEffectMask.Slimed);

        // Explicit visualEffect on a built-in key overrides instead of bitwise-ORing built-in flags.
        StatusEffectDefinition overridden = new()
        {
            Key = "burning",
            VisualEffect = ActorVisualEffectMask.Frostbite,
        };
        overridden.VisualMask.Should().Be(ActorVisualEffectMask.Frostbite);
    }

    [Fact]
    public void ServerGameConfig_RequiresRestartForNpcsAndLifecycleAdapterRoutesEvents()
    {
        ServerGameConfig.RestartRequiredDocuments.Should().Contain("npcs");

        ScriptDocument doc = new()
        {
            Version = 1,
            Rules =
            [
                new ScriptRule
                {
                    Id = "join_msg",
                    Event = "on_player_join",
                    Condition = new ScriptCondition { WorldId = "skyhaven", MinLevel = 5 },
                    Actions = [new ScriptAction { Type = "reply", Text = "Welcome {player} to {world}!" }],
                },
            ],
        };
        ScriptRuntime runtime = ScriptRuntime.LoadFromDocuments([("test_mod", doc, "mem")]);
        RecordingScriptContext ctx = new();
        WorldScriptObserver adapter = new(runtime, ctx, () => 10UL, 77UL);

        // Filtered out when level < 5
        adapter.OnWorldEvent(new Abstractions.World.WorldLifecycleEvent(
            Abstractions.World.WorldLifecycleEventKind.PlayerJoined,
            "skyhaven",
            IsNight: false,
            IsBloodMoon: false,
            PlayerConnectionId: 5UL,
            PlayerName: "Bob",
            PlayerLevel: 2));
        ctx.Replies.Should().BeEmpty();

        // Delivered when player world and level satisfy conditions
        adapter.OnWorldEvent(new Abstractions.World.WorldLifecycleEvent(
            Abstractions.World.WorldLifecycleEventKind.PlayerJoined,
            "skyhaven",
            IsNight: false,
            IsBloodMoon: false,
            PlayerConnectionId: 5UL,
            PlayerName: "Bob",
            PlayerLevel: 5));
        ctx.Replies.Should().ContainSingle().Which.Should().Be((5UL, "Welcome Bob to skyhaven!"));
    }

    private sealed class RecordingScriptContext : IScriptContext
    {
        public System.Collections.Generic.List<(ulong ConnId, string Message)> Replies { get; } = [];
        public void Announce(string worldId, string message) { }
        public void Reply(ulong playerConnectionId, string message) => this.Replies.Add((playerConnectionId, message));
        public void GrantItem(ulong playerConnectionId, string itemCode, int count) { }
        public void GrantGold(ulong playerConnectionId, int amount) { }
        public void GrantXp(ulong playerConnectionId, int amount) { }
        public void ApplyEffect(ulong playerConnectionId, string effectKey, float durationSeconds, int level) { }
        public void SummonMonster(string worldId, ulong nearConnectionId, string monsterId, int count) { }
        public void SetWeather(string worldId, string weather) { }
        public void SetNightEvent(string worldId, string eventName) { }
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
