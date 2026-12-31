// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Contracts.Adventures.Fishing.S2C;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Networking.Player.Activities;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Random;
using Carbon.Simulation.Fishing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The contest as the client plays it (ADR-208 D3): at once, from its own button, against a server far away.</summary>
public sealed class FishFightSessionTests
{
    private const float FrameSeconds = 1f / 60f;

    private readonly List<string> _refusals = [];

    [Theory]
    [InlineData(1UL, true)]
    [InlineData(2UL, true)]
    [InlineData(3UL, true)]
    [InlineData(4UL, false)]
    [InlineData(5UL, false)]
    public void AContestAt200MillisecondsWithJitter_NeverJumpsBack_AndEndsAsTheServerSays(ulong seed, bool plays)
    {
        FarServer server = new(seed, _refusals);
        FishingSession fishing = server.Session;
        server.Strike();
        float drawn = 0f;
        FishFightState seenEnd = default;
        for (int frame = 0; frame < 60 * 30 && server.ClientPhase != FishingPhase.Caught && server.ClientPhase != FishingPhase.Lost; frame++)
        {
            server.Deliver(frame * FrameSeconds);
            FishFightView view = fishing.Fight;
            bool held = plays && view.IsRunning && view.Current.Mark > view.Current.Zone + (view.Setup!.ZoneSize / 2) + (view.Current.Speed * 4);
            fishing.Advance(FrameSeconds, held);
            FishFightView after = fishing.Fight;
            if (after.IsRunning)
            {
                // The moment of the contest on screen, in steps.
                float now = after.Current.Step - 1 + after.Blend;
                if (after.Current.Step > 0)
                {
                    now.Should().BeGreaterThanOrEqualTo(drawn, $"frame {frame} draws no earlier moment than the last");
                    drawn = now;
                }

                seenEnd = after.Current;
            }
        }

        seenEnd.Outcome.Should().Be(plays ? FishFightOutcome.Landed : FishFightOutcome.Lost);
        server.State.Should().Be(seenEnd, "the server replayed the same contest to the same end");
        server.ClientPhase.Should().Be(plays ? FishingPhase.Caught : FishingPhase.Lost);
        server.Refused.Should().Be(0, "an honest client is never refused");
        server.Batches.Should().BeGreaterThan(5, "steps go several times a second, not once at the end");
        fishing.Fight.IsRunning.Should().BeFalse();
        _refusals.Should().Equal(plays ? [] : ["fishing.lost"]);
    }

    [Fact]
    public void ARefusedBatch_IsSentAgain()
    {
        List<(ushort First, byte Count)> sent = [];
        OpStatus answer = OpStatus.Conflict;
        FishingSession fishing = new(
            (_, _) => Task.FromResult(OpStatus.Ok), () => Task.FromResult(OpStatus.Ok),
            (first, count, _) =>
            {
                sent.Add((first, count));
                OpStatus now = answer;
                answer = OpStatus.Ok;
                return Task.FromResult(now);
            },
            _refusals.Add);
        Start(fishing);

        for (int frame = 0; frame < 26; frame++)
        {
            fishing.Advance(FrameSeconds, held: false);
        }

        sent.Should().HaveCount(2);
        sent[0].First.Should().Be(0);
        sent[1].First.Should().Be(0, "nothing was taken");
        sent[1].Count.Should().BeGreaterThan(sent[0].Count);
        _refusals.Should().BeEmpty();
    }

    [Fact]
    public void APressInAContest_IsTakenAndSendsNeitherCastNorReel()
    {
        List<string> sent = [];
        FishingSession fishing = new(
            (_, _) =>
            {
                sent.Add("cast");
                return Task.FromResult(OpStatus.Ok);
            },
            () =>
            {
                sent.Add("reel");
                return Task.FromResult(OpStatus.Ok);
            },
            (_, _, _) => Task.FromResult(OpStatus.Ok),
            _refusals.Add);
        Start(fishing);

        fishing.TryAct(Vector2.Zero, new ChunkWorld2D(new ProceduralWorldGenerator(1337UL))).Should().BeTrue();

        sent.Should().BeEmpty();
    }

    [Theory]
    [InlineData(FishingPhase.Caught)]
    [InlineData(FishingPhase.Lost)]
    [InlineData(FishingPhase.Cancelled)]
    public void TheServersEnd_TakesTheContestAway(FishingPhase end)
    {
        FishingSession fishing = new(
            (_, _) => Task.FromResult(OpStatus.Ok), () => Task.FromResult(OpStatus.Ok), (_, _, _) => Task.FromResult(OpStatus.Ok), _refusals.Add);
        Start(fishing);
        fishing.Fight.IsRunning.Should().BeTrue();

        using FishingChangedEvent status = new() { Phase = end, TileX = 1 };
        fishing.OnStatus(status);

        fishing.Fight.IsRunning.Should().BeFalse();
        fishing.IsFighting.Should().BeFalse();
    }

    private static void Start(FishingSession fishing)
    {
        using FishingChangedEvent status = new() { Phase = FishingPhase.Fighting, TileX = 1 };
        fishing.OnStatus(status);
        using FishFightStartedEvent started = Started();
        fishing.OnFight(started);
    }

    private static FishFightStartedEvent Started() => new()
    {
        ZoneSize = 3000,
        MarkStart = 1500,
        GaugeStart = 3000,
        Fill = 56,
        Drain = 56,
        GraceSteps = 30,
        MaxSteps = 1200,
        Rise = 56,
        Fall = 44,
        TopSpeed = 400,
        Bounce = 350,
        Moves = new FishMoveWire[] { new() { Target = 7000, Steps = 40 }, new() { Target = 7000, Steps = 60 }, new() { Target = 2500, Steps = 40 } },
    };

    // The server's side of one contest behind a link of 100 ms each way, give or take 40, that keeps the order.
    private sealed class FarServer
    {
        private readonly DeterministicRandom[] _random;
        private readonly Queue<(float At, Action Arrive)> _up = new();
        private readonly Queue<(float At, Action Arrive)> _down = new();
        private readonly FishFightSetup _setup;
        private FishFightState _state;
        private float _now;

        public FarServer(ulong seed, List<string> refusals)
        {
            _random = [new DeterministicRandom(seed)];
            this.Session = new FishingSession(
                (_, _) => Task.FromResult(OpStatus.Ok), () => Task.FromResult(OpStatus.Ok), this.Play, refusals.Add);
            using FishFightStartedEvent started = Started();
            _setup = FishFightPlay.Read(started);
            _state = FishFightRule.Start(_setup);
        }

        public FishingSession Session { get; }

        public FishFightState State => _state;

        public FishingPhase ClientPhase => this.Session.View.Phase;

        public int Refused { get; private set; }

        public int Batches { get; private set; }

        public void Strike() => this.Send(_down, () => Start(this.Session));

        public void Deliver(float now)
        {
            _now = now;
            while (_up.TryPeek(out (float At, Action Arrive) up) && up.At <= now)
            {
                _ = _up.Dequeue();
                up.Arrive();
            }

            while (_down.TryPeek(out (float At, Action Arrive) down) && down.At <= now)
            {
                _ = _down.Dequeue();
                down.Arrive();
            }
        }

        private void Send(Queue<(float At, Action Arrive)> link, Action arrive)
        {
            float at = _now + 0.06f + (_random[0].NextFloat() * 0.08f);
            link.Enqueue((at, arrive));
        }

        private Task<OpStatus> Play(ushort first, byte count, ulong held)
        {
            TaskCompletionSource<OpStatus> answer = new();
            this.Send(_up, () =>
            {
                this.Batches++;

                // The strike was at time 0 here.
                long elapsed = (long)(_now * FishFightRule.StepsPerSecond);
                FishBatchVerdict verdict = FishFightReferee.Take(_setup, ref _state, first, count, held, elapsed);
                this.Refused += verdict == FishBatchVerdict.Taken && !FishFightReferee.IsBehind(in _state, elapsed) ? 0 : 1;
                this.Send(_down, () => answer.SetResult(OpStatus.Ok));
                if (_state.Outcome != FishFightOutcome.Running)
                {
                    FishingPhase end = _state.Outcome == FishFightOutcome.Landed ? FishingPhase.Caught : FishingPhase.Lost;
                    this.Send(_down, () =>
                    {
                        using FishingChangedEvent status = new() { Phase = end, TileX = 1, ItemId = 374 };
                        this.Session.OnStatus(status);
                    });
                }
            });
            return answer.Task;
        }
    }
}
