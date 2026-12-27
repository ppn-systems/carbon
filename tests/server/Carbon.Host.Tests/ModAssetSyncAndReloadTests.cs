// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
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
using Carbon.Configuration.Modding.Scripting;
using Carbon.Contracts.Social.Commands;
using Carbon.Infrastructure.Config;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Carbon.Host.Tests;

public sealed class ModAssetSyncAndReloadTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), $"carbon-host-reload-mods-{Guid.NewGuid():N}");

    [Fact]
    public async Task Reload_UpdatesScriptRulesModSlashCommandsAndAssetManifestTransactionally()
    {
        string configDir = Path.Combine(_tempRoot, "config");
        string modsDir = Path.Combine(_tempRoot, "mods");
        string modDir = Path.Combine(modsDir, "dynamic_mod");
        _ = Directory.CreateDirectory(configDir);
        _ = Directory.CreateDirectory(Path.Combine(modDir, "scripts"));
        _ = Directory.CreateDirectory(Path.Combine(modDir, "assets", "localization"));

        await File.WriteAllTextAsync(Path.Combine(configDir, "items.json"), """{"version":1,"items":[]}""");
        await File.WriteAllTextAsync(Path.Combine(modDir, "mod.json"), """{"id":"dynamic_mod","name":"Dynamic Mod","version":"1.0.0"}""");
        string locPath = Path.Combine(modDir, "assets", "localization", "en.ini");
        await File.WriteAllTextAsync(locPath, "[items]\nx=one\n");

        string scriptPath = Path.Combine(modDir, "scripts", "pack.script.json");
        await File.WriteAllTextAsync(
            scriptPath,
            """
            {
              "version": 1,
              "rules": [
                {
                  "id": "cmd_hello",
                  "event": "on_command",
                  "command": "dynhello",
                  "description": "Dynamic greeting",
                  "actions": [ { "type": "reply", "text": "v1-reply" } ]
                }
              ]
            }
            """);

        GameConfigStore store = GameConfigStore.Load(configDir, modsDirectory: modsDir);
        using TickAllocationHarness harness = TickAllocationHarness.Create(
            players: 1,
            sink: new RecordingOutboundSink());
        AuthoritativeWorld world = harness.World;
        ulong connId = harness.Connections[0];
        ChatParts chat = new(new ChatRules(), world.Sinks.Chat, null, () => world.CurrentTick);
        world.Shared.Notices.Set(chat.Notices);
        world.Shared.BlockList.Set(chat.BlockLists);

        RoleCatalog roles = RoleCatalog.CreateDefault();
        RoleCommandAuthorization auth = new(roles);
        ConnectionRoleTracker tracker = new(auth);
        Guid accId = Guid.NewGuid();
        CompiledRole playerRole = tracker.RegisterSession(connId, accId, "alice", roles.DefaultRoleId);

        ReloadableScriptRuntime reloadableScripts = new(ScriptRuntime.LoadFromMods(store.LoadedMods));
        WorldScriptContext context = new(harness.Directory.Operator, chat.Notices, null, () => world.CurrentTick, NullLogger.Instance);
        ModScriptRolls rolls = new(TestGameplayEntropy.Create(77UL));
        CommandDispatcher dispatcher = BuiltInCommandCatalog.CreateDispatcher(new BuiltInCommandDependencies
        {
            World = harness.Directory.Operator,
            Loop = harness.Directory,
            Sessions = harness.Directory,
            Roster = chat.Roster,
            ChatModeration = chat.Moderator,
            OutboundSink = world.Sinks.Commands,
            Authorization = auth,
            RoleTracker = tracker,
            Accounts = NSubstitute.Substitute.For<IAccountStore>(),
            RememberTokens = new InMemoryRememberTokenStore(),
            Logger = NullLogger.Instance,
            ModCatalog = store,
            ModScripts = reloadableScripts,
            ModScriptContext = context,
            ModScriptRolls = rolls,
        });

        store.AddModReloadStep(nextMods =>
        {
            ScriptRuntime compiled = ScriptRuntime.LoadFromMods(nextMods);
            IReadOnlyList<ISlashCommand> ext = new Application.Commands.BuiltIn.ModScriptCommands(
                compiled,
                context,
                rolls,
                harness.Directory.Operator,
                chat.Roster,
                world.TickRate).CreateCommands();
            return () =>
            {
                reloadableScripts.Replace(compiled);
                dispatcher.ReplaceExtensionCommands(ext);
            };
        });

        List<uint> assetReloadVersions = [];
        store.AssetManifestChanged += outcome => assetReloadVersions.Add(outcome.ManifestVersion);

        CommandCaller caller = new(connId, accId, "Alice", playerRole);
        CommandOutcome first = await dispatcher.ExecuteAsync(caller, "/dynhello").ConfigureAwait(true);
        first.Code.Should().Be(CommandFeedbackCode.ModScriptMessage);
        first.Args[0].Should().Be("v1-reply");

        // Edit script + add new command + edit asset without editing any config/*.json document.
        await File.WriteAllTextAsync(
            scriptPath,
            """
            {
              "version": 1,
              "rules": [
                {
                  "id": "cmd_hello",
                  "event": "on_command",
                  "command": "dynhello2",
                  "description": "Updated greeting",
                  "actions": [ { "type": "reply", "text": "v2-reply" } ]
                }
              ]
            }
            """);
        await File.WriteAllTextAsync(locPath, "[items]\nx=two\n");

        _ = store.Reload();

        CommandOutcome removedOld = await dispatcher.ExecuteAsync(caller, "/dynhello").ConfigureAwait(true);
        removedOld.Code.Should().Be(CommandFeedbackCode.UnknownCommand);

        CommandOutcome updatedNew = await dispatcher.ExecuteAsync(caller, "/dynhello2").ConfigureAwait(true);
        updatedNew.Code.Should().Be(CommandFeedbackCode.ModScriptMessage);
        updatedNew.Args[0].Should().Be("v2-reply");

        assetReloadVersions.Should().Equal(2u);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }
}
