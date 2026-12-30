// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Contracts.Social.Commands;
using Carbon.Host.Tests.Fakes;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>What an operator's order does when the server or its database is in trouble (ADR-137).</summary>
public sealed class OperatorOrderTests
{
    [Fact]
    public async Task Stop_WhenTheStoresFail_StillAsksForTheShutdownAfterTheAnswer()
    {
        using OrderDesk desk = new();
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
        using OrderDesk desk = new();
        desk.World.FlushDirtyPersistenceAsync(default).ReturnsForAnyArgs(Task.FromException(new IOException("disk full")));

        CommandOutcome outcome = await desk.RunAsync(desk.Console, "/save").ConfigureAwait(true);

        outcome.IsError.Should().BeTrue();
        outcome.Code.Should().Be(CommandFeedbackCode.Failed);
        outcome.Args.Should().Equal("save");
    }

    [Fact]
    public async Task Ban_WhenTheSignInsCannotBeDeleted_StillExpelsAndNamesTheStep()
    {
        using CarbonDatabase db = CarbonDatabase.CreateInMemory();
        db.BeforeWriteHook = (table, op) =>
        {
            if (table == "remember_tokens" && op == "DELETE")
            {
                throw new IOException("database is locked");
            }
        };
        using OrderDesk desk = new(accounts: db.Accounts, tokens: db.RememberTokens);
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
        using CarbonDatabase db = CarbonDatabase.CreateInMemory();
        int tokenDeletes = 0;
        db.BeforeWriteHook = (table, _) =>
        {
            if (table == "accounts")
            {
                throw new IOException("disk full");
            }
        };
        db.AfterWriteHook = (table, op) =>
        {
            if (table == "remember_tokens" && op == "DELETE")
            {
                tokenDeletes++;
            }
        };
        AccountRecord mallory = new(Guid.NewGuid(), "Mallory", "MALLORY", new PasswordVerifier(string.Empty), DateTimeOffset.UnixEpoch, false);
        (await db.Accounts.TryCreateAsync(mallory).ConfigureAwait(true)).Should().BeTrue();
        using OrderDesk desk = new(db.Accounts, db.RememberTokens);

        CommandOutcome outcome = await desk.RunAsync(desk.Console, "/ban Mallory").ConfigureAwait(true);

        desk.Disconnect.Received(1).DisconnectAccount(mallory.Id, 0UL, string.Empty);
        tokenDeletes.Should().Be(1);
        outcome.Code.Should().Be(CommandFeedbackCode.BanStepFailed);
        outcome.Args.Should().Equal("Mallory", CommandFeedbackTokens.BanFlag);
    }
}
