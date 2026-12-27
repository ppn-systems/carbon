// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.Chat;
using Carbon.Application.Commands;
using Carbon.Application.Modding;
using Carbon.Application.Permissions;
using Carbon.Application.World;
using Carbon.Configuration.Modding.Scripting;
using Carbon.Configuration.Modding.Scripting.Model;
using Carbon.Contracts.Social.Commands;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Each rule of a mod command has its own right, and its chance cannot be foretold.</summary>
public sealed class ModRuleRightsTests
{
    [Fact]
    public async Task Command_WithAFreeRuleAndAGoldRule_GivesAPlayerOnlyTheFreeOne()
    {
        ScriptRuntime scripts = TestScripts.Load("test_mod", new ScriptDocument
        {
            Rules =
            [
                new ScriptRule { Id = "free", Event = "on_command", Command = "feast", Actions = [new ScriptAction { Type = "reply", Text = "free" }] },
                new ScriptRule
                {
                    Id = "paid",
                    Event = "on_command",
                    Command = "feast",
                    RequiredPermission = CommandPermissions.Gold,
                    Actions = [new ScriptAction { Type = "grant_gold", Amount = 100 }],
                },
            ],
        });
        using TickAllocationHarness harness = TickAllocationHarness.Create(players: 1, sink: new RecordingOutboundSink());
        AuthoritativeWorld world = harness.World;
        ulong connection = harness.Connections[0];
        ChatParts chat = new(new ChatRules(), world.Sinks.Chat, null, () => world.CurrentTick);
        RecordingScriptContext context = new();
        RoleCatalog roles = RoleCatalog.CreateDefault();
        RoleCommandAuthorization authorization = new(roles);
        ConnectionRoleTracker tracker = new(authorization);
        Guid account = Guid.NewGuid();
        CommandCaller player = new(connection, account, "Alice", tracker.RegisterSession(connection, account, "alice", roles.DefaultRoleId));
        CommandDispatcher dispatcher = BuiltInCommandCatalog.CreateDispatcher(new BuiltInCommandDependencies
        {
            World = harness.Directory.Operator,
            Loop = harness.Directory,
            Sessions = harness.Directory,
            Roster = chat.Roster,
            ChatModeration = chat.Moderator,
            OutboundSink = world.Sinks.Commands,
            Authorization = authorization,
            RoleTracker = tracker,
            Accounts = NSubstitute.Substitute.For<IAccountStore>(),
            RememberTokens = new InMemoryRememberTokenStore(),
            Logger = NullLogger.Instance,
            ModScripts = scripts,
            ModScriptContext = context,
            ModScriptRolls = new ModScriptRolls(TestGameplayEntropy.Create(77UL)),
        });

        dispatcher.BuildCommandTree(player).Should().Contain(static entry => entry.Contains("feast", StringComparison.Ordinal));
        CommandOutcome outcome = await dispatcher.ExecuteAsync(player, "/feast");

        outcome.Code.Should().Be(CommandFeedbackCode.ModScriptMessage);
        outcome.Args[0].Should().Be("free");
        context.Gold.Should().Be(0, "the gold rule asks for a right a player does not have");

        CompiledRole gm = authorization.ResolveRole("gm");
        CommandOutcome both = await dispatcher.ExecuteAsync(new CommandCaller(connection, account, "Alice", gm), "/feast");
        both.IsError.Should().BeFalse();
        context.Gold.Should().Be(100);

        CompiledRole nobody = new("nobody", 0, hasWildcardAll: false, FrozenSet<string>.Empty, []);
        CommandCaller stranger = new(connection, account, "Alice", nobody);
        dispatcher.BuildCommandTree(stranger).Should().NotContain(static entry => entry.Contains("feast", StringComparison.Ordinal));
        (await dispatcher.ExecuteAsync(stranger, "/feast")).Code.Should().Be(CommandFeedbackCode.PermissionDenied);
    }

    [Fact]
    public void Event_TwiceOnOneTick_DoesNotAlwaysRollTheSame()
    {
        ScriptRuntime scripts = TestScripts.Load("test_mod", new ScriptDocument
        {
            Rules =
            [
                new ScriptRule
                {
                    Id = "lucky",
                    Event = "on_player_join",
                    Condition = new ScriptCondition { Chance = 0.5f },
                    Actions = [new ScriptAction { Type = "reply", Text = "won" }],
                },
            ],
        });
        RecordingScriptContext context = new();
        ulong tick = 0UL;
        WorldScriptObserver observer = new(scripts, context, () => tick, new ModScriptRolls(TestGameplayEntropy.Create(77UL)));
        List<(int First, int Second)> pairs = [];
        for (tick = 1UL; tick <= 200UL; tick++)
        {
            pairs.Add((Join(observer, context), Join(observer, context)));
        }

        pairs.Should().Contain(static pair => pair.First != pair.Second);
    }

    private static int Join(WorldScriptObserver observer, RecordingScriptContext context)
    {
        int before = context.Replies.Count;
        observer.OnWorldEvent(new WorldLifecycleEvent(WorldLifecycleEventKind.PlayerJoined, "skyhaven", false, false, 5UL, "Bob", 1));
        return context.Replies.Count - before;
    }
}
