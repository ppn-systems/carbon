// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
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
}
