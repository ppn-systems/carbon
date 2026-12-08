// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.Persistence;
using Carbon.Application.Chat;
using Carbon.Application.Commands;
using Carbon.Application.Permissions;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Social;
using Carbon.Infrastructure.Persistence.InMemory;
using Carbon.Maps.Worlds;
using Carbon.Simulation.ECS.Components;
using Carbon.Survival.Components;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>End-to-end tick-queued slash command execution on <see cref="AuthoritativeWorld"/> and <see cref="WorldDirectory"/> (ADR-065).</summary>
public sealed class CommandExecutionTests
{
    [Fact]
    public async Task WorldCommands_TpGiveGoldHealGodTimeWeather_ExecuteSafelyOnTick()
    {
        using TickAllocationHarness worldHarness = TickAllocationHarness.Create(players: 1, sink: new AuthoritativeWorldMultiplayerTests.RecordingOutboundSink());
        AuthoritativeWorld world = worldHarness.World;
        ulong connId = worldHarness.Connections[0];
        AuthoritativeWorldMultiplayerTests.RecordingOutboundSink sink = (AuthoritativeWorldMultiplayerTests.RecordingOutboundSink)world.OutboundSink;

        FakeClock clock = new();
        CommandDispatcher dispatcher = CreateDispatcherForWorld(world, connId, clock, out CommandCaller owner, out ChatService chat);
        chat.OnPlayerEntered(connId, world.Players.TryGetByConnection(connId, out PlayerState? pState) ? pState.SourceCharacter.Id : Guid.NewGuid(), pState!.SourceCharacter.Name, pState.Session.PlayerNetworkId);

        async Task<CommandOutcome> RunCommandAsync(string cmd)
        {
            clock.Advance(TimeSpan.FromSeconds(1));
            Task<CommandOutcome> pending = dispatcher.ExecuteAsync(owner, cmd);
            world.StepFixedTick();
            return await pending.ConfigureAwait(true);
        }

        // /tp 15 22 & /pos
        CommandOutcome tpRes = await RunCommandAsync("/tp 15 22").ConfigureAwait(true);
        tpRes.IsError.Should().BeFalse();
        tpRes.Code.Should().Be(CommandFeedbackCode.Teleported);

        CommandOutcome posRes = await RunCommandAsync("/pos").ConfigureAwait(true);
        posRes.IsError.Should().BeFalse();
        posRes.Args[1].Should().Be("15");
        posRes.Args[2].Should().Be("22");

        // /give & /gold
        string firstItemCode = world.ItemRules.ItemCatalog.All[0].Code;
        CommandOutcome giveRes = await RunCommandAsync($"/give {firstItemCode} 3").ConfigureAwait(true);
        giveRes.IsError.Should().BeFalse();
        giveRes.Code.Should().Be(CommandFeedbackCode.ItemGiven);
        world.Players.TryGetByConnection(connId, out pState).Should().BeTrue();
        pState!.Inventory.CountItem(world.ItemRules.ItemCatalog.All[0].Id).Should().BeGreaterThanOrEqualTo(3);

        CommandOutcome goldRes = await RunCommandAsync("/gold 500").ConfigureAwait(true);
        goldRes.IsError.Should().BeFalse();
        goldRes.Code.Should().Be(CommandFeedbackCode.CurrencyUpdated);
        pState.Wallet.Gold.Should().Be(500L);

        // /summon rejects unknown monster cleanly
        CommandOutcome summonRes = await RunCommandAsync("/summon nonexistent_dragon 99").ConfigureAwait(true);
        summonRes.Code.Should().Be(CommandFeedbackCode.MonsterNotFound, "invalid monster ID is rejected cleanly");

        // /god makes player immune to damage pulses and drowning drain while ticking
        CommandOutcome godOn = await RunCommandAsync("/god on").ConfigureAwait(true);
        godOn.Code.Should().Be(CommandFeedbackCode.GodModeToggled);
        godOn.Args[1].Should().Be("on");
        pState.IsGodMode.Should().BeTrue();

        HealthComponent maxHp = world.Simulation.Entities.GetHealth(pState.Entity);
        world.Simulation.Entities.SetHealth(pState.Entity, new HealthComponent(5f, maxHp.Max));
        if (world.Simulation.Entities.HasComponent<NeedsComponent>(pState.Entity))
        {
            ref NeedsComponent needs = ref world.Simulation.Entities.GetComponent<NeedsComponent>(pState.Entity);
            needs.Food = 0f;
        }

        world.StepFixedTick();
        world.Simulation.Entities.GetHealth(pState.Entity).Current.Should().Be(maxHp.Max, "god mode restores and protects HP during tick");
        pState.IsDead.Should().BeFalse();

        // /time & /weather sync environment without mutating monotonic tick counter
        ulong tickBeforeEnv = world.CurrentTick;
        CommandOutcome timeRes = await RunCommandAsync("/time set night").ConfigureAwait(true);
        timeRes.Code.Should().Be(CommandFeedbackCode.TimeSet);
        world.CurrentTick.Should().Be(tickBeforeEnv + 1UL, "/time never resets monotonic CurrentTick");

        CommandOutcome freezeRes = await RunCommandAsync("/time freeze on").ConfigureAwait(true);
        freezeRes.Code.Should().Be(CommandFeedbackCode.TimeFrozen);
        freezeRes.Args[0].Should().Be("frozen");

        CommandOutcome weatherRes = await RunCommandAsync("/weather thunder").ConfigureAwait(true);
        weatherRes.Code.Should().Be(CommandFeedbackCode.WeatherSet);
        sink.EnvironmentSyncs.Should().Contain(e => e.ConnectionId == connId && e.Environment.Weather == WeatherKind.Thunder && e.Environment.IsTimeFrozen);
    }

    [Fact]
    public async Task ZoneCommand_TransfersPlayerBetweenWorldsWithoutPortal()
    {
        WorldTemplateCatalog catalog = WorldTemplateCatalog.LoadEmbedded();
        NullOutboundSink sink = new();
        IAccountStore accounts = NSubstitute.Substitute.For<IAccountStore>();
        InMemoryRememberTokenStore tokens = new();
        WorldDirectory directory = new(catalog, t => new AuthoritativeWorldDependencies
        {
            WorldId = t.WorldId,
            WorldKind = t.WorldKind,
            GeneratorKind = t.GeneratorKind,
            WorldSeed = t.WorldSeed,
            TileSize = t.TileSize,
            Frequency = t.Frequency,
            TickRate = 30,
            ChunkDeltaStore = NSubstitute.Substitute.For<IChunkDeltaStore>(),
            CharacterStore = NSubstitute.Substitute.For<ICharacterStore>(),
            OutboundSink = sink,
        });

        CharacterRecord hero = new(Guid.NewGuid(), Guid.NewGuid(), "Traveler", 1, default, 0f, 0f, 100f, 100f, 0, [], DateTimeOffset.UtcNow);
        directory.TryEnterWorld(77UL, hero).Status.Should().Be(OpStatus.Ok);

        RoleCatalog roles = RoleCatalog.CreateDefault();
        RoleCommandAuthorization auth = new(roles);
        ConnectionRoleTracker tracker = new(auth);
        CompiledRole gm = tracker.RegisterSession(77UL, hero.AccountId, "traveler", "gm");
        ChatService chat = new(new ChatRules(), sink, directory, null, () => directory.CurrentTick);
        chat.OnPlayerEntered(77UL, hero.Id, hero.Name, 1001UL);

        CommandDispatcher dispatcher = BuiltInCommandCatalog.CreateDispatcher(new BuiltInCommandDependencies
        {
            World = directory,
            ZoneTransfer = directory,
            Roster = chat,
            ChatModeration = chat,
            OutboundSink = sink,
            Authorization = auth,
            RoleTracker = tracker,
            Accounts = accounts,
            RememberTokens = tokens,
            Logger = NullLogger.Instance,
        });

        CommandCaller caller = new(77UL, hero.AccountId, hero.Name, gm);
        CommandOutcome zoneRes = await dispatcher.ExecuteAsync(caller, "/zone overworld").ConfigureAwait(true);

        zoneRes.IsError.Should().BeFalse();
        zoneRes.Code.Should().Be(CommandFeedbackCode.ZoneTransferred);
        zoneRes.Args.Should().Equal("Traveler", "overworld");
        directory.ResolveForConnection(77UL).WorldId.Should().Be("overworld");

        // Second player spawns in starter world; /tp <player> <target> moves them across worlds to Traveler.
        CharacterRecord anchorTarget = new(Guid.NewGuid(), Guid.NewGuid(), "Escort", 1, default, 0f, 0f, 100f, 100f, 0, [], DateTimeOffset.UtcNow);
        directory.TryEnterWorld(78UL, anchorTarget).Status.Should().Be(OpStatus.Ok);
        chat.OnPlayerEntered(78UL, anchorTarget.Id, anchorTarget.Name, 1002UL);
        directory.ResolveForConnection(78UL).WorldId.Should().Be(directory.DefaultWorld.WorldId);

        Task<CommandOutcome> crossTpTask = dispatcher.ExecuteAsync(caller, "/tp Escort Traveler");
        for (int i = 0; i < 10 && !crossTpTask.IsCompleted; i++)
        {
            directory.StepFixedTick();
            await Task.Delay(5).ConfigureAwait(true);
        }

        CommandOutcome crossTp = await crossTpTask.ConfigureAwait(true);
        crossTp.IsError.Should().BeFalse();
        crossTp.Code.Should().Be(CommandFeedbackCode.Teleported);
        crossTp.Args[0].Should().Be("Escort");
        crossTp.Args[1].Should().Be("overworld");
        directory.ResolveForConnection(78UL).WorldId.Should().Be("overworld");

        // Non-console /help attaches paginated entries in AdditionalLines without OutboundSink coupling.
        CommandOutcome helpRes = await dispatcher.ExecuteAsync(caller, "/help 1").ConfigureAwait(true);
        helpRes.IsError.Should().BeFalse();
        helpRes.Code.Should().Be(CommandFeedbackCode.HelpHeader);
        helpRes.AdditionalLines.Should().NotBeNull();
        helpRes.AdditionalLines!.Should().NotBeEmpty();
        helpRes.AdditionalLines![0].Code.Should().Be(CommandFeedbackCode.HelpEntry);
    }

    private static CommandDispatcher CreateDispatcherForWorld(
        AuthoritativeWorld world,
        ulong connId,
        TimeProvider clock,
        out CommandCaller ownerCaller,
        out ChatService chat)
    {
        RoleCatalog roles = RoleCatalog.CreateDefault();
        RoleCommandAuthorization auth = new(roles);
        ConnectionRoleTracker tracker = new(auth);
        chat = new ChatService(new ChatRules(), world.OutboundSink, world, null, () => world.CurrentTick);
        Guid accountId = Guid.NewGuid();
        CompiledRole ownerRole = tracker.RegisterSession(connId, accountId, "owner", "owner");
        _ = world.Players.TryGetByConnection(connId, out PlayerState? playerState);
        ownerCaller = new CommandCaller(connId, accountId, playerState!.SourceCharacter.Name, ownerRole);
        return BuiltInCommandCatalog.CreateDispatcher(new BuiltInCommandDependencies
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
            Time = clock,
        });
    }

    private sealed class FakeClock : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan delta) => _now += delta;
    }
}
