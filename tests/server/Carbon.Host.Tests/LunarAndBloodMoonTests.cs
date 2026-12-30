// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Application.Chat;
using Carbon.Application.Commands;
using Carbon.Application.Commands.BuiltIn;
using Carbon.Application.Permissions;
using Carbon.Application.World;
using Carbon.Application.World.Core;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Players;
using Carbon.Contracts.Maps.Environment;
using Carbon.Contracts.Maps.Environment.S2C;
using Carbon.Contracts.Social.Commands;
using Carbon.Creatures.Spawning.Config;
using Carbon.Maps.Generators;
using Carbon.Primitives.Random;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Carbon.Host.Tests;

public sealed class LunarAndBloodMoonTests
{
    private const ushort TickRate = 30;
    private const ulong TicksPerDay = (ulong)(WorldProgression.DefaultDayLengthSeconds * TickRate);
    private const ulong TicksPerHour = TicksPerDay / 24UL;
    private static readonly GameplayEntropy s_entropy = new(GameplayKey.FromBytes("fixed-test-key!!"u8), bootSalt: 1UL, tickRate: TickRate);

    [Fact]
    public void BloodMoonNights_ComeFromTheServersSecret_AndDifferBetweenRuns()
    {
        BloodMoonConfig config = new() { MinDayNumber = 0, CooldownDays = 0, PityMaxDays = 1000, FullMoonChance = 0.5f, OtherMoonChance = 0.5f };

        List<int> first = Nights(bootSalt: 1UL);

        first.Should().NotBeEmpty();
        Nights(bootSalt: 1UL).Should().Equal(first, "the same secret and salt give the same nights");
        Nights(bootSalt: 2UL).Should().NotEqual(first, "a restart takes a new salt");

        List<int> Nights(ulong bootSalt)
        {
            GameplayEntropy entropy = new(GameplayKey.FromBytes("fixed-test-key!!"u8), bootSalt, TickRate);
            WorldEnvironmentState state = new();
            List<int> nights = [];
            for (int day = 0; day < 60; day++)
            {
                state.SetNightEventManual(NightEventKind.None, (ulong)day * TicksPerDay, TickRate);
                state.StepLunarEvents(((ulong)day * TicksPerDay) + (TicksPerHour * 11UL), TickRate, isOverworld: true, config, entropy, out bool red);
                if (red)
                {
                    nights.Add(day);
                }
            }

            return nights;
        }
    }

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
            hub.StepLunarEvents(noonTick, TickRate, isOverworld: false, config, s_entropy, out _);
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
            overworld.StepLunarEvents(duskWarningTick, TickRate, isOverworld: true, config, s_entropy, out bool warnChanged);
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
            overworld.StepLunarEvents(nightTick, TickRate, isOverworld: true, config, s_entropy, out _);
            if (overworld.ActiveNightEvent == NightEventKind.BloodMoon && overworld.NightEventPhase == NightEventPhase.Active)
            {
                activeObserved = true;
            }

            ulong dawnTick = dayBase + (TicksPerHour * 20UL); // 10:00 + 20h = 06:00 next day
            overworld.StepLunarEvents(dawnTick, TickRate, isOverworld: true, config, s_entropy, out _);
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
            sink: new RecordingOutboundSink());
        AuthoritativeWorld world = harness.World;
        ulong connId = harness.Connections[0];
        RecordingOutboundSink sink =
            (RecordingOutboundSink)world.Sinks.Commands;

        ManualClock clock = new(new DateTimeOffset(2026, 12, 8, 12, 0, 0, TimeSpan.Zero));
        RoleCatalog roles = RoleCatalog.CreateDefault();
        RoleCommandAuthorization auth = new(roles);
        ConnectionRoleTracker tracker = new(auth);
        ChatParts chat = new(new ChatRules(), world.Sinks.Chat, null);
        Guid accountId = Guid.NewGuid();
        CompiledRole ownerRole = tracker.RegisterSession(connId, accountId, "owner", "owner");
        _ = world.Players.TryGetByConnection(connId, out PlayerState? pState);
        CommandCaller owner = new(connId, accountId, pState!.SourceCharacter.Name, ownerRole);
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
            Accounts = TestWorld.EphemeralDatabase.Accounts,
            RememberTokens = TestWorld.EphemeralDatabase.RememberTokens,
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
        byte expectedNewMoon = WorldEnvironmentChangedEvent.EncodeMoonPhaseOverride(MoonPhase.NewMoon);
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
        world.Features.AdminReads.GetEnvironmentSnapshot().ActiveNightEvent.Should().Be(NightEventKind.BloodMoon);
        world.Features.AdminReads.GetEnvironmentSnapshot().NightEventPhase.Should().Be(NightEventPhase.Active);
        world.Features.AdminReads.GetEnvironmentSnapshot().IsBloodMoon.Should().BeTrue();
        sink.EnvironmentSyncs.Should().Contain(e =>
            e.ConnectionId == connId &&
            e.Environment.ActiveNightEvent == NightEventKind.BloodMoon &&
            e.Environment.NightEventPhase == NightEventPhase.Active);

        CommandOutcome clearBlood = await RunCommandAsync("/event clear").ConfigureAwait(true);
        clearBlood.IsError.Should().BeFalse();
        world.Features.AdminReads.GetEnvironmentSnapshot().ActiveNightEvent.Should().Be(NightEventKind.None);
        world.Features.AdminReads.GetEnvironmentSnapshot().IsBloodMoon.Should().BeFalse();

        _ = await RunCommandAsync("/time set 12").ConfigureAwait(true);
        CommandOutcome warned = await RunCommandAsync("/event bloodmoon").ConfigureAwait(true);
        warned.Args[1].Should().Be(CommandFeedbackTokens.Warning);
        world.Features.AdminReads.GetEnvironmentSnapshot().IsBloodMoon.Should().BeFalse("a blood moon only warned of is not one yet");
        _ = await RunCommandAsync("/event clear").ConfigureAwait(true);

        CommandOutcome autoMoon = await RunCommandAsync("/moon auto").ConfigureAwait(true);
        autoMoon.IsError.Should().BeFalse();
        autoMoon.Args[1].Should().Be(CommandFeedbackTokens.Auto);
        world.Features.AdminReads.GetEnvironmentSnapshot().MoonPhaseOverride.Should().Be(WorldEnvironmentChangedEvent.AutoMoonPhase);
    }
}
