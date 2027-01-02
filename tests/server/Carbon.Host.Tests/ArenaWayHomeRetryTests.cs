// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Travel;
using Carbon.Application.World.Arenas;
using Carbon.Application.World.Core.Spatial;
using Carbon.Contracts.Adventures.Towers;
using Carbon.Contracts.Common;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Xunit;
using Climber = Carbon.Host.Tests.TowerWorldFixture.Climber;
using Hero = Carbon.Host.Tests.RiftWorldFixture.Hero;

namespace Carbon.Host.Tests;

/// <summary>A move home that fails is tried again, a second later and never twice at once.</summary>
public sealed class ArenaWayHomeRetryTests
{
    private const ulong RetryTicks = 30UL;

    [Fact]
    public async Task SendOut_AfterAFailedMove_MovesAgainOnceTheWaitIsOver()
    {
        Moves moves = new();

        moves.Tick().Should().BeTrue();
        await moves.EndAsync(OpStatus.NotFound);
        int waited = moves.TicksUntilSentAgain();

        waited.Should().Be((int)RetryTicks + 1);
        moves.Started.Should().Be(2);
        moves.Log.Lines.Should().ContainSingle().Which.Should().Contain("7").And.Contain(nameof(OpStatus.NotFound));
    }

    [Fact]
    public async Task SendOut_AfterAMoveThatThrew_MovesAgain_AndLogsIt()
    {
        Moves moves = new();

        moves.Tick().Should().BeTrue();
        await moves.ThrowAsync();

        moves.TicksUntilSentAgain().Should().Be((int)RetryTicks + 1);
        moves.Log.Lines.Should().ContainSingle();
    }

    [Fact]
    public void SendOut_WhileTheMoveIsUnderway_StartsNoSecond_EvenAfterForget()
    {
        Moves moves = new();

        moves.Tick().Should().BeTrue();
        moves.Home.Forget(7UL);
        for (int tick = 0; tick < 3 * (int)RetryTicks; tick++)
        {
            moves.Tick().Should().BeFalse("the first move has not ended");
        }

        moves.Started.Should().Be(1);
    }

    [Fact]
    public async Task SendOut_ForgottenDuringAMoveThatFails_StillWaits()
    {
        Moves moves = new();

        // What a refused entry does: the player is taken out and put back while the move runs.
        moves.Tick().Should().BeTrue();
        moves.Home.Forget(7UL);
        await moves.EndAsync(OpStatus.Conflict);

        moves.TicksUntilSentAgain().Should().Be((int)RetryTicks + 1);
    }

    [Fact]
    public async Task ReturnAsync_PlayerWhoLeftMeanwhile_IsNotSent()
    {
        // Somebody who disconnected or was moved out reads as being in another world; the journeys refuse to travel.
        ArenaReturn back = new(new Elsewhere(), "tower", "skyhaven", default, WorldTransferPurpose.Tower, static _ => false);

        (await back.ReturnAsync(7UL)).Should().Be(OpStatus.Ok);
    }

    [Fact]
    public async Task TowerClimber_WhoseFirstTripHomeFailed_IsSentAgain_WithoutReconnecting()
    {
        using TowerWorldFixture f = new();
        Climber hero = f.Join();
        await f.EnterAsync(hero);

        // A commit in flight holds the record, and the tower lets nobody go with it held.
        f.Tower.Features.SaveHolds.Hold(hero.Record.Id);
        (await f.SendAsync(hero, WorldAsks.Tower.Leave)).Error.Should().Be(TowerError.None);
        f.Step(3);
        f.WorldOf(hero).Should().BeSameAs(f.Tower, "the first trip was refused");

        f.Tower.Features.SaveHolds.Release(hero.Record.Id);
        f.Step(2 * TowerWorldFixture.TickRate);

        f.WorldOf(hero).Should().BeSameAs(f.Town);
    }

    [Fact]
    public async Task RiftMember_WhoseFirstTripHomeFailed_IsSentAgain_WithoutReconnecting()
    {
        using RiftWorldFixture f = new();
        Hero[] party = f.Party("An", "Binh", "Chi");
        await f.SendAsync(party[0], WorldAsks.Rift.Open, 1);
        await f.SendAsync(party[1], WorldAsks.Rift.Agree);
        await f.SendAsync(party[2], WorldAsks.Rift.Agree);
        f.Step(3);

        f.Rift.Features.SaveHolds.Hold(party[0].Record.Id);
        await f.SendAsync(party[0], WorldAsks.Rift.Leave);
        f.Step(3);
        f.WorldOf(party[0]).Should().BeSameAs(f.Rift, "the first trip was refused");

        f.Rift.Features.SaveHolds.Release(party[0].Record.Id);
        f.Step(2 * RiftWorldFixture.TickRate);

        f.WorldOf(party[0]).Should().BeSameAs(f.Town);
    }

    // One connection, sent out on every tick as a census does, with a move that the test ends by hand.
    private sealed class Moves
    {
        private TaskCompletionSource<OpStatus> _move = new();

        public Moves() =>
            this.Home.SetReturnCallback(
                _ =>
                {
                    this.Started++;
                    _move = new TaskCompletionSource<OpStatus>();
                    return _move.Task;
                },
                RetryTicks,
                this.Log);

        public ArenaWayHome Home { get; } = new();

        public RecordingLogger Log { get; } = new();

        public int Started { get; private set; }

        public bool Tick()
        {
            bool sent = this.Home.SendOut(7UL);
            this.Home.SwapLocked();
            _ = this.Home.Dispatch();
            return sent;
        }

        // On a pool thread, where the move goes on before the call returns.
        public Task EndAsync(OpStatus status) => Task.Run(() => _move.SetResult(status));

        public Task ThrowAsync() => Task.Run(() => _move.SetException(new InvalidOperationException("the world cannot take anyone")));

        // The ticks that refuse before one sends again; the first of them takes in how the move ended.
        public int TicksUntilSentAgain()
        {
            int refused = 0;
            while (!this.Tick() && refused < 100)
            {
                refused++;
            }

            return refused;
        }
    }

    private sealed class Elsewhere : IWorldJourneys
    {
        public string WorldIdOf(ulong connectionId) => "skyhaven";

        public ValueTask<WorldTransferOutcome> TravelAsync(WorldJourney journey, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public OpStatus CheckBalloon(ulong connectionId, string targetWorldId, int tileX, int tileY) =>
            throw new NotSupportedException();
    }

    private sealed class RecordingLogger : ILogger
    {
        public List<string> Lines { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            this.Lines.Add(formatter(state, exception));
    }
}
