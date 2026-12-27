// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Social.Commands;
using Carbon.Host.Tests.Fakes;
using FluentAssertions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>What an operator's order does when the server or its database is in trouble (ADR-137).</summary>
public sealed class OperatorOrderTests
{
    [Fact]
    public async Task Stop_WhenTheStoresFail_StillAsksForTheShutdownAfterTheAnswer()
    {
        OrderDesk desk = new();
        desk.World.FlushDirtyPersistenceAsync(default).ReturnsForAnyArgs(Task.FromException(new IOException("disk full")));

        CommandOutcome outcome = await desk.RunAsync(desk.Console, "/stop").ConfigureAwait(true);

        outcome.Code.Should().Be(CommandFeedbackCode.ServerStopping);
        desk.Lifecycle.DidNotReceive().RequestShutdown();
        outcome.AfterAnswer?.Invoke();
        desk.Lifecycle.Received(1).RequestShutdown();
    }

    [Fact]
    public async Task Command_ThatThrows_SaysItFailedNotThatItWasMistyped()
    {
        OrderDesk desk = new();
        desk.World.FlushDirtyPersistenceAsync(default).ReturnsForAnyArgs(Task.FromException(new IOException("disk full")));

        CommandOutcome outcome = await desk.RunAsync(desk.Console, "/save").ConfigureAwait(true);

        outcome.IsError.Should().BeTrue();
        outcome.Code.Should().Be(CommandFeedbackCode.Failed);
        outcome.Args.Should().Equal("save");
    }

    [Fact]
    public async Task Ban_WhenTheSignInsCannotBeDeleted_StillExpelsAndNamesTheStep()
    {
        IRememberTokenStore tokens = Substitute.For<IRememberTokenStore>();
        tokens.RevokeAccountAsync(default, default).ThrowsAsyncForAnyArgs(new IOException("database is locked"));
        OrderDesk desk = new(tokens: tokens);
        CommandCaller target = await desk.JoinAsync(11UL, "Mallory").ConfigureAwait(true);

        CommandOutcome outcome = await desk.RunAsync(desk.Console, "/ban Mallory grief").ConfigureAwait(true);

        (await desk.StoredAsync("Mallory").ConfigureAwait(true)).IsBanned.Should().BeTrue();
        desk.World.Received(1).ExpelAccount(target.AccountId);
        desk.Disconnect.Received(1).DisconnectAccount(target.AccountId, 0UL, "grief");
        outcome.Code.Should().Be(CommandFeedbackCode.PlayerBanned);
        outcome.AdditionalLines.Should().ContainSingle()
            .Which.Should().BeEquivalentTo(CommandOutcome.Fail(CommandFeedbackCode.BanStepFailed, "Mallory", CommandFeedbackTokens.BanSignIns));
    }

    [Fact]
    public async Task Ban_WhenTheFlagCannotBeWritten_StillExpelsAndDoesNotCallItABan()
    {
        IAccountStore accounts = Substitute.For<IAccountStore>();
        AccountRecord mallory = new(Guid.NewGuid(), "Mallory", "MALLORY", new PasswordVerifier(string.Empty), DateTimeOffset.UnixEpoch, false);
        accounts.FindByUsernameAsync("MALLORY", Arg.Any<CancellationToken>()).Returns(mallory);
        accounts.SetBannedAsync(default, default, default).ThrowsAsyncForAnyArgs(new IOException("disk full"));
        IRememberTokenStore tokens = Substitute.For<IRememberTokenStore>();
        OrderDesk desk = new(accounts, tokens);

        CommandOutcome outcome = await desk.RunAsync(desk.Console, "/ban Mallory").ConfigureAwait(true);

        desk.Disconnect.Received(1).DisconnectAccount(mallory.Id, 0UL, string.Empty);
        await tokens.Received(1).RevokeAccountAsync(mallory.Id, Arg.Any<CancellationToken>()).ConfigureAwait(true);
        outcome.Code.Should().Be(CommandFeedbackCode.BanStepFailed);
        outcome.Args.Should().Equal("Mallory", CommandFeedbackTokens.BanFlag);
    }
}
