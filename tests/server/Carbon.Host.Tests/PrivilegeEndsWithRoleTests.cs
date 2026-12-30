// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.Security;
using Carbon.Application.Chat;
using Carbon.Application.Commands;
using Carbon.Application.Commands.BuiltIn;
using Carbon.Application.Permissions;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Sidecar;
using Carbon.Contracts.Social.Commands;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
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
        using CarbonDatabase db = CarbonDatabase.CreateInMemory();
        AccountStore accounts = db.Accounts;
        AccountRecord account = new(Guid.NewGuid(), "Tester", "TESTER", new PasswordVerifier(string.Empty), DateTimeOffset.UnixEpoch, false, "gm");
        _ = await accounts.TryCreateAsync(account).ConfigureAwait(true);
        _ = tracker.RegisterSession(connection, account.Id, account.Username, account.RoleId);
        ChatParts chat = new(new ChatRules(), world.Sinks.Chat, null);
        chat.Presence.OnPlayerEntered(connection, player!.SourceCharacter.Id, "Tester", player.Session.PlayerNetworkId);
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
            Accounts = accounts,
            RememberTokens = TestWorld.EphemeralDatabase.RememberTokens,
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
        player!.IsGodMode = true;

        world.Features.CreativeModes.EnforceSingleplayerPolicy(allowCheats: false, GameMode.Survival, null).Should().Be(OpStatus.Ok);

        player.IsGodMode.Should().BeFalse();
    }
}
