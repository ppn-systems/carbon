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
using Carbon.Contracts.Maps;
using Carbon.Contracts.Maps.S2C;
using Carbon.Contracts.Social;
using Carbon.Creatures.Spawning.Config;
using Carbon.Infrastructure.Persistence.InMemory;
using Carbon.Maps.Generators;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Carbon.Host.Tests;

public sealed class LunarAndBloodMoonTests
{
    private const ushort TickRate = 30;
    private const ulong TicksPerDay = (ulong)(WorldProgression.DefaultDayLengthSeconds * TickRate);
    private const ulong TicksPerHour = TicksPerDay / 24UL;

    [Fact]
    public void WorldEnvironmentState_BloodMoonScheduler_RespectsMinDayCooldownPityAndOverworldOnly()
    {
        BloodMoonConfig config = new()
        {
            MinDayNumber = 3,
            CooldownDays = 3,
            PityMaxDays = 6,
            FullMoonChance = 0f,
            OtherMoonChance = 0f,
        };

        // TownHub / non-Overworld never schedules natural Blood Moons even after pity window.
        WorldEnvironmentState hub = new();
        for (int day = 0; day <= 10; day++)
        {
            ulong noonTick = ((ulong)day * TicksPerDay) + (TicksPerHour * 3UL);
            hub.StepLunarEvents(noonTick, TickRate, isOverworld: false, config, worldSeed: 42UL, out _);
            hub.ActiveNightEvent.Should().Be(NightEventKind.None);
        }

        // Overworld: Day 1 and Day 2 never trigger; Day 7 hits pity (lunarDayIndex >= 6), triggers Warning at 17:30,
        // transitions to Active at 19:00, and ends cleanly at dawn 05:00.
        WorldEnvironmentState overworld = new();
        bool warningObserved = false;
        bool activeObserved = false;
        bool endedObserved = false;

        // Scan lunar day 0..8 across warning (18:00), night (20:00), and dawn (06:00 next day).
        for (int lunarDay = 0; lunarDay <= 8; lunarDay++)
        {
            ulong dayBase = (ulong)lunarDay * TicksPerDay;
            ulong duskWarningTick = dayBase + (TicksPerHour * 8UL); // 10:00 + 8h = 18:00
            overworld.StepLunarEvents(duskWarningTick, TickRate, isOverworld: true, config, worldSeed: 42UL, out bool warnChanged);
            if (lunarDay < 6)
            {
                overworld.ActiveNightEvent.Should().Be(NightEventKind.None);
            }
            else if (overworld.ActiveNightEvent == NightEventKind.BloodMoon && overworld.NightEventPhase == NightEventPhase.Warning)
            {
                warningObserved = true;
                warnChanged.Should().BeTrue();
            }

            ulong nightTick = dayBase + (TicksPerHour * 10UL); // 10:00 + 10h = 20:00
            overworld.StepLunarEvents(nightTick, TickRate, isOverworld: true, config, worldSeed: 42UL, out _);
            if (overworld.ActiveNightEvent == NightEventKind.BloodMoon && overworld.NightEventPhase == NightEventPhase.Active)
            {
                activeObserved = true;
            }

            ulong dawnTick = dayBase + (TicksPerHour * 20UL); // 10:00 + 20h = 06:00 next day
            overworld.StepLunarEvents(dawnTick, TickRate, isOverworld: true, config, worldSeed: 42UL, out _);
            if (activeObserved && overworld.ActiveNightEvent == NightEventKind.None)
            {
                endedObserved = true;
            }
        }

        warningObserved.Should().BeTrue();
        activeObserved.Should().BeTrue();
        endedObserved.Should().BeTrue();
    }

    [Fact]
    public async Task MoonAndEventCommands_UpdateAuthoritativeEnvironmentAndSyncClients()
    {
        using TickAllocationHarness harness = TickAllocationHarness.Create(
            players: 1,
            sink: new AuthoritativeWorldMultiplayerTests.RecordingOutboundSink());
        AuthoritativeWorld world = harness.World;
        ulong connId = harness.Connections[0];
        AuthoritativeWorldMultiplayerTests.RecordingOutboundSink sink =
            (AuthoritativeWorldMultiplayerTests.RecordingOutboundSink)world.OutboundSink;

        FakeClock clock = new();
        RoleCatalog roles = RoleCatalog.CreateDefault();
        RoleCommandAuthorization auth = new(roles);
        ConnectionRoleTracker tracker = new(auth);
        ChatService chat = new(new ChatRules(), world.OutboundSink, world, null, () => world.CurrentTick);
        Guid accountId = Guid.NewGuid();
        CompiledRole ownerRole = tracker.RegisterSession(connId, accountId, "owner", "owner");
        _ = world.Players.TryGetByConnection(connId, out PlayerState? pState);
        CommandCaller owner = new(connId, accountId, pState!.SourceCharacter.Name, ownerRole);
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
            Time = clock,
        });

        async Task<CommandOutcome> RunCommandAsync(string cmd)
        {
            clock.Advance(TimeSpan.FromSeconds(1));
            Task<CommandOutcome> pending = dispatcher.ExecuteAsync(owner, cmd);
            world.StepFixedTick();
            return await pending.ConfigureAwait(true);
        }

        CommandOutcome setNewMoon = await RunCommandAsync("/moon new").ConfigureAwait(true);
        setNewMoon.IsError.Should().BeFalse();
        setNewMoon.Code.Should().Be(CommandFeedbackCode.MoonSet);
        setNewMoon.Args[0].Should().Be("new");
        byte expectedNewMoon = WorldEnvironmentSync.EncodeMoonPhaseOverride(MoonPhase.NewMoon);
        sink.EnvironmentSyncs.Should().Contain(e => e.ConnectionId == connId && e.Environment.MoonPhaseOverride == expectedNewMoon);

        CommandOutcome queryMoon = await RunCommandAsync("/moon query").ConfigureAwait(true);
        queryMoon.Code.Should().Be(CommandFeedbackCode.MoonQuery);
        queryMoon.Args[1].Should().Be("new");
        queryMoon.Args[2].Should().Be(CommandFeedbackTokens.Manual);

        CommandOutcome setTimeNight = await RunCommandAsync("/time set 22").ConfigureAwait(true);
        setTimeNight.IsError.Should().BeFalse();

        CommandOutcome startBlood = await RunCommandAsync("/event bloodmoon").ConfigureAwait(true);
        startBlood.IsError.Should().BeFalse();
        startBlood.Code.Should().Be(CommandFeedbackCode.NightEventUpdated);
        startBlood.Args[0].Should().Be(CommandFeedbackTokens.BloodMoon);
        startBlood.Args[1].Should().Be(CommandFeedbackTokens.Active);
        world.GetEnvironmentSnapshot().ActiveNightEvent.Should().Be(NightEventKind.BloodMoon);
        world.GetEnvironmentSnapshot().NightEventPhase.Should().Be(NightEventPhase.Active);
        sink.EnvironmentSyncs.Should().Contain(e =>
            e.ConnectionId == connId &&
            e.Environment.ActiveNightEvent == NightEventKind.BloodMoon &&
            e.Environment.NightEventPhase == NightEventPhase.Active);

        CommandOutcome clearBlood = await RunCommandAsync("/event clear").ConfigureAwait(true);
        clearBlood.IsError.Should().BeFalse();
        world.GetEnvironmentSnapshot().ActiveNightEvent.Should().Be(NightEventKind.None);

        CommandOutcome autoMoon = await RunCommandAsync("/moon auto").ConfigureAwait(true);
        autoMoon.IsError.Should().BeFalse();
        autoMoon.Args[1].Should().Be(CommandFeedbackTokens.Auto);
        world.GetEnvironmentSnapshot().MoonPhaseOverride.Should().Be(WorldEnvironmentSync.AutoMoonPhase);
    }

    private sealed class FakeClock : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan delta) => _now += delta;
    }
}
