// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.Persistence;
using Carbon.Application.Chat;
using Carbon.Application.Commands;
using Carbon.Application.Permissions;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Social;
using Carbon.Host.Tests.Fakes;
using Carbon.Infrastructure.Persistence.InMemory;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>God mode, creative mode and flight end with the role that allowed them (ADR-137).</summary>
public sealed class PrivilegeEndsWithRoleTests
{
    [Theory]
    [InlineData("/deop Tester")]
    [InlineData("/role Tester moderator")]
    public async Task RoleTaken_EndsGodModeCreativeAndFlight(string line)
    {
        using TickAllocationHarness harness = TickAllocationHarness.Create(players: 1);
        AuthoritativeWorld world = harness.World;
        ulong connection = harness.Connections[0];
        world.Players.TryGetByConnection(connection, out PlayerState? player).Should().BeTrue();

        RoleCatalog roles = RoleCatalog.CreateDefault();
        RoleCommandAuthorization authorization = new(roles);
        ConnectionRoleTracker tracker = new(authorization);
        InMemoryAccountStore accounts = new();
        AccountRecord account = new(Guid.NewGuid(), "Tester", "TESTER", new PasswordVerifier(string.Empty), DateTimeOffset.UnixEpoch, false, "gm");
        _ = await accounts.TryCreateAsync(account).ConfigureAwait(true);
        _ = tracker.RegisterSession(connection, account.Id, account.Username, account.RoleId);
        ChatParts chat = new(new ChatRules(), world.OutboundSink, null, () => world.CurrentTick);
        chat.Presence.OnPlayerEntered(connection, player!.SourceCharacter.Id, "Tester", player.Session.PlayerNetworkId);
        CommandDispatcher dispatcher = BuiltInCommandCatalog.CreateDispatcher(new BuiltInCommandDependencies
        {
            World = world,
            Roster = chat.Roster,
            ChatModeration = chat.Moderator,
            OutboundSink = world.OutboundSink,
            Authorization = authorization,
            RoleTracker = tracker,
            Accounts = accounts,
            RememberTokens = new InMemoryRememberTokenStore(),
            Logger = NullLogger.Instance,
        });

        CommandCaller console = CommandCaller.CreateConsole(roles.ResolveRoleOrDefault("owner"));
        foreach (string setup in new[] { "/god Tester on", "/gamemode creative Tester" })
        {
            (await TickPump.AnswerAsync(dispatcher.ExecuteAsync(console, setup), world.StepFixedTick).ConfigureAwait(true))
                .IsError.Should().BeFalse(setup);
        }

        world.TrySetCreativeFlight(connection, true).Should().Be(OpStatus.Ok);
        player.IsGodMode.Should().BeTrue();

        CommandOutcome outcome = await TickPump.AnswerAsync(dispatcher.ExecuteAsync(console, line), world.StepFixedTick).ConfigureAwait(true);

        outcome.Code.Should().Be(CommandFeedbackCode.RoleUpdated);
        player.IsGodMode.Should().BeFalse();
        player.IsCreative.Should().BeFalse();
        player.IsCreativeFlying.Should().BeFalse();
    }

    [Fact]
    public void SingleplayerCheatsTurnedOff_EndsGodMode()
    {
        using TickAllocationHarness harness = TickAllocationHarness.Create(players: 1);
        AuthoritativeWorld world = harness.World;
        world.Players.TryGetByConnection(harness.Connections[0], out PlayerState? player).Should().BeTrue();
        ISingleplayerCheatsOverride cheats = Substitute.For<ISingleplayerCheatsOverride>();
        world.ConfigureAccessPolicy(singleplayerMode: true, GameMode.Survival, cheats, roleTracker: null);
        player!.IsGodMode = true;

        world.EnforceSingleplayerGameModePolicy(allowCheats: false, GameMode.Survival).Should().Be(OpStatus.Ok);

        player.IsGodMode.Should().BeFalse();
    }
}
