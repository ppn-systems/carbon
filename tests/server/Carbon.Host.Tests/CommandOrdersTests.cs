// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Application.Commands.Orders;
using Carbon.Application.Permissions;
using Carbon.Contracts.Social.Commands;
using Carbon.Host.Tests.Fakes;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>An order given over the network runs to its end, one per connection at a time (ADR-137).</summary>
public sealed class CommandOrdersTests
{
    private static readonly TimeSpan s_patience = TimeSpan.FromSeconds(10);

    private readonly RecordingAnswers _answers = new();
    private readonly TaskCompletionSource<CommandOutcome> _running = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly ICommandDispatcher _dispatcher = Substitute.For<ICommandDispatcher>();
    private CancellationToken _given;

    private CommandOrders Create(CancellationToken serverStopping)
    {
        _dispatcher.ExecuteAsync(default!, default!, default).ReturnsForAnyArgs(call =>
        {
            _given = call.Arg<CancellationToken>();
            return _running.Task.WaitAsync(_given);
        });
        return new CommandOrders(_dispatcher, new CommandAnswerDelivery(_answers, () => 7UL, logger: null), logger: null, serverStopping);
    }

    private static CommandCaller Caller(ulong connection) =>
        new(connection, Guid.NewGuid(), "Op", RoleCatalog.CreateDefault().ResolveRoleOrDefault("owner"));

    [Fact]
    public async Task Order_InTheMaking_RefusesASecondOfTheSameConnectionOnly()
    {
        CommandOrders orders = this.Create(CancellationToken.None);
        Task first = orders.RunAsync(Caller(1UL), 5, "/save");

        await Eventually.CompletesAsync(orders.RunAsync(Caller(1UL), 5, "/save"), "the command ends").ConfigureAwait(true);
        Task other = orders.RunAsync(Caller(2UL), 6, "/save");

        _answers.Lines.Should().Equal((1UL, CommandFeedbackCode.RateLimited));
        _running.SetResult(CommandOutcome.Ok(CommandFeedbackCode.WorldSaved));
        await Eventually.CompletesAsync(Task.WhenAll(first, other), "the command ends").ConfigureAwait(true);
        _answers.Lines.Skip(1).Should().BeEquivalentTo([(1UL, CommandFeedbackCode.WorldSaved), (2UL, CommandFeedbackCode.WorldSaved)]);

        await Eventually.CompletesAsync(orders.RunAsync(Caller(1UL), 5, "/save"), "the command ends").ConfigureAwait(true);
        _answers.Lines[^1].Should().Be((1UL, CommandFeedbackCode.WorldSaved), "the connection is free once its order is done");
    }

    [Fact]
    public async Task Order_IsEndedByTheEndOfTheServerAndByNothingElse()
    {
        using CancellationTokenSource server = new();
        CommandOrders orders = this.Create(server.Token);

        Task order = orders.RunAsync(Caller(1UL), 5, "/backup");
        _given.Should().Be(server.Token, "no time limit of a request reaches the command");
        await server.CancelAsync().ConfigureAwait(true);

        await Eventually.CompletesAsync(order, "the command ends").ConfigureAwait(true);
        _answers.Lines.Should().BeEmpty();
    }

    [Fact]
    public async Task Answer_LeavesBeforeWhatWaitedForIt()
    {
        CommandOrders orders = this.Create(CancellationToken.None);
        List<int> sentWhenItRan = [];
        _running.SetResult(CommandOutcome.Ok(CommandFeedbackCode.ServerStopping) with { AfterAnswer = () => sentWhenItRan.Add(_answers.Lines.Count) });

        await Eventually.CompletesAsync(orders.RunAsync(Caller(1UL), 5, "/stop"), "the command ends").ConfigureAwait(true);

        sentWhenItRan.Should().Equal(1);
        _answers.Sequences.Should().Equal([5], "the answer names the request it answers");
    }

    [Theory]
    [InlineData("/save", "save")]
    [InlineData("/backup", "backup")]
    public async Task SlowOrder_SaysAfterTwoSecondsThatItHasBegun(string line, string name)
    {
        TimerClock clock = new(new DateTimeOffset(2026, 12, 24, 10, 0, 0, TimeSpan.Zero));
        ICommandOutboundSink sink = Substitute.For<ICommandOutboundSink>();
        TaskCompletionSource written = new(TaskCreationOptions.RunContinuationsAsynchronously);
        OrderDesk desk = new(time: clock, sink: sink, backup: written.Task);
        // A store that works synchronously, as Microsoft.Data.Sqlite does: the flush of /save blocks and comes back finished.
        using ManualResetEventSlim flushed = new();
        desk.World.FlushDirtyPersistenceAsync(default).ReturnsForAnyArgs(call =>
        {
            flushed.Wait(s_patience);
            return Task.CompletedTask;
        });
        CommandCaller owner = await desk.JoinAsync(1UL, "Op", "owner").ConfigureAwait(true);
        sink.ClearReceivedCalls();

        Task<CommandOutcome> order = desk.RunAsync(owner, line);
        clock.Advance(TimeSpan.FromSeconds(1.9));
        sink.DidNotReceiveWithAnyArgs().SendCommandFeedbackEvent(default, default, default, default!, default);
        clock.Advance(TimeSpan.FromSeconds(0.2));
        // The notice follows the clock on another thread.
        await Eventually.UntilAsync(() => sink.ReceivedCalls().Any(), "the notice is sent", pauseMilliseconds: 5).ConfigureAwait(true);

        sink.Received(1).SendCommandFeedbackEvent(
            1UL, CommandFeedbackCode.CommandStarted, false, Arg.Is<string[]>(a => a.Single() == name), 100UL);
        order.IsCompleted.Should().BeFalse();
        written.SetResult();
        flushed.Set();
        (await Eventually.CompletesAsync(order, "the command ends").ConfigureAwait(true)).IsError.Should().BeFalse();
    }

    private sealed class RecordingAnswers : ICommandAnswerPort
    {
        private readonly List<(ulong Connection, CommandFeedbackCode Code)> _lines = [];

        public List<ushort> Sequences { get; } = [];

        public IReadOnlyList<(ulong Connection, CommandFeedbackCode Code)> Lines
        {
            get
            {
                lock (_lines)
                {
                    return [.. _lines];
                }
            }
        }

        public ValueTask AnswerAsync(ulong connectionId, ushort sequenceId, CommandFeedbackCode code, bool isError, string[] args, ulong serverTick)
        {
            lock (_lines)
            {
                _lines.Add((connectionId, code));
                this.Sequences.Add(sequenceId);
            }

            return ValueTask.CompletedTask;
        }
    }
}
