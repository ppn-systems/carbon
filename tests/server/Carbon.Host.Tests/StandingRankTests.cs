// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Contracts.Social.Commands;
using Carbon.Host.Tests.Fakes;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// One rule for every command that changes somebody's standing: the caller outranks both the target and the role handed
/// out, strictly, and the console outranks all (ADR-137).
/// </summary>
public sealed class StandingRankTests
{
    private const CommandFeedbackCode Outranked = CommandFeedbackCode.TargetHigherPriority;

    [Theory]
    // caller, target, line, answer
    [InlineData("moderator", "player", "/mute Target 60", CommandFeedbackCode.PlayerMuted)]
    [InlineData("moderator", "moderator", "/mute Target 60", Outranked)]
    [InlineData("moderator", "player", "/unmute Target", CommandFeedbackCode.PlayerUnmuted)]
    [InlineData("moderator", "moderator", "/unmute Target", Outranked)]
    [InlineData("moderator", "admin", "/unmute Target", Outranked)]
    [InlineData("moderator", "moderator", "/kick Target", Outranked)]
    [InlineData("admin", "gm", "/ban Target", CommandFeedbackCode.PlayerBanned)]
    [InlineData("admin", "admin", "/ban Target", Outranked)]
    [InlineData("admin", "gm", "/unban Target", CommandFeedbackCode.PlayerUnbanned)]
    [InlineData("admin", "admin", "/unban Target", Outranked)]
    [InlineData("admin", "owner", "/unban Target", Outranked)]
    // target and role handed out
    [InlineData("admin", "player", "/role Target gm", CommandFeedbackCode.RoleUpdated)]
    [InlineData("admin", "player", "/role Target admin", Outranked)]
    [InlineData("admin", "player", "/role Target owner", Outranked)]
    [InlineData("admin", "admin", "/role Target player", Outranked)]
    [InlineData("admin", "player", "/op Target", Outranked)]
    [InlineData("owner", "player", "/op Target", CommandFeedbackCode.RoleUpdated)]
    [InlineData("owner", "player", "/role Target owner", Outranked)]
    [InlineData("admin", "gm", "/deop Target", CommandFeedbackCode.RoleUpdated)]
    [InlineData("admin", "admin", "/deop Target", Outranked)]
    public async Task Command_ByARank_IsAnsweredByTheRule(string callerRole, string targetRole, string line, CommandFeedbackCode answer)
    {
        using OrderDesk desk = new();
        CommandCaller caller = await desk.JoinAsync(10UL, "Caller", callerRole).ConfigureAwait(true);
        _ = await desk.JoinAsync(11UL, "Target", targetRole).ConfigureAwait(true);

        CommandOutcome outcome = await desk.RunAsync(caller, line).ConfigureAwait(true);

        outcome.Code.Should().Be(answer);
        if (answer == Outranked)
        {
            (await desk.StoredAsync("Target").ConfigureAwait(true)).RoleId.Should().Be(targetRole, "a refused order changes nothing");
        }
    }

    [Theory]
    [InlineData("moderator", "/unmute Caller")]
    [InlineData("admin", "/deop Caller")]
    public async Task Command_OnOneself_IsRefused(string role, string line)
    {
        using OrderDesk desk = new();
        CommandCaller caller = await desk.JoinAsync(10UL, "Caller", role).ConfigureAwait(true);

        CommandOutcome outcome = await desk.RunAsync(caller, line).ConfigureAwait(true);

        outcome.Code.Should().Be(Outranked);
        (await desk.StoredAsync("Caller").ConfigureAwait(true)).RoleId.Should().Be(role);
    }

    [Fact]
    public async Task Console_OutranksAnOwner()
    {
        using OrderDesk desk = new();
        AccountRecord owner = await desk.AccountAsync("Target", "owner").ConfigureAwait(true);

        CommandOutcome outcome = await desk.RunAsync(desk.Console, "/role Target player").ConfigureAwait(true);

        outcome.Code.Should().Be(CommandFeedbackCode.RoleUpdated);
        (await desk.StoredAsync(owner.Username).ConfigureAwait(true)).RoleId.Should().Be("player");
    }
}
