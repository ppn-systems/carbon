// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Networking.Connection;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The round trip to the server: when it is asked, and what is made of the answers.</summary>
public sealed class PingMeterTests
{
    private readonly ManualClock _clock = new();
    private readonly ScriptedTarget _target = new();
    private readonly PingMeter _meter;

    public PingMeterTests() => _meter = new PingMeter(_target, _clock);

    [Fact]
    public async Task Reading_AfterSeveralAnswers_ShowsTheMedianOfTheLastThreeWithAverageAndWorst()
    {
        foreach (double answer in new[] { 40d, 500d, 42d, 44d })
        {
            await this.Ask(answer).ConfigureAwait(true);
        }

        _meter.Reading.Should().Be(new PingReading(PingState.Measured, 44, 157, 500, 0));
    }

    [Fact]
    public async Task Reading_AnAnswerOlderThanAMinute_CountsNoMore()
    {
        await this.Ask(900d).ConfigureAwait(true);
        await this.Ask(50d).ConfigureAwait(true);
        _clock.Advance(TimeSpan.FromSeconds(57));
        await this.Ask(60d).ConfigureAwait(true);

        _meter.Reading.Should().Be(new PingReading(PingState.Measured, 55, 55, 60, 0));
    }

    [Fact]
    public async Task Reading_APingWithoutAnAnswer_IsLostAndLeavesTheNumberOfTheOthers()
    {
        await this.Ask(40d).ConfigureAwait(true);
        await this.Ask(failure: new TimeoutException()).ConfigureAwait(true);

        _meter.Reading.Should().Be(new PingReading(PingState.Measured, 40, 40, 40, 1));
    }

    [Fact]
    public async Task Reading_AnAnswerAfterThreeSeconds_IsLost()
    {
        await this.Ask(3001d).ConfigureAwait(true);

        _meter.Reading.Should().Be(new PingReading(PingState.Unknown, 0, 0, 0, 1));
    }

    [Fact]
    public async Task Reading_ThreeLostInARow_ShowsNoNumber()
    {
        await this.Ask(40d).ConfigureAwait(true);
        for (int i = 0; i < 3; i++)
        {
            await this.Ask(failure: new TimeoutException()).ConfigureAwait(true);
        }

        _meter.Reading.State.Should().Be(PingState.Unknown);
        _meter.Reading.Lost.Should().Be(3);
    }

    [Fact]
    public async Task Reading_ALinkBrokenAndRebuilt_NeverShowsTheOldNumber()
    {
        await this.Ask(40d).ConfigureAwait(true);
        _target.Link = null;

        _meter.Reading.Should().Be(PingReading.Unknown, "the link is broken");
        _meter.Step();
        _meter.IsAsking.Should().BeFalse("nothing is asked while the link is down");

        _target.Link = new object();
        _meter.Reading.Should().Be(PingReading.Unknown, "the new link has answered nothing yet");
        await this.Ask(70d).ConfigureAwait(true);

        _meter.Reading.Should().Be(new PingReading(PingState.Measured, 70, 70, 70, 0));
    }

    [Fact]
    public async Task Step_BeforeTheInterval_AsksNothingAndNeverTwoAtOnce()
    {
        _meter.Step();
        await this.Asked(1).ConfigureAwait(true);

        _clock.Advance(PingMeter.Interval * 3);
        _meter.Step();
        _meter.Step();
        _target.Asked.Should().Be(1, "the first ping is still on its way");

        _target.Answer(30d);
        await Eventually.UntilAsync(() => !_meter.IsAsking, "the answer is taken").ConfigureAwait(true);
        _meter.Step();
        await this.Asked(2).ConfigureAwait(true);
        _target.Answer(30d);
        await Eventually.UntilAsync(() => !_meter.IsAsking, "the answer is taken").ConfigureAwait(true);

        _clock.Advance(PingMeter.Interval - TimeSpan.FromMilliseconds(1));
        _meter.Step();
        _meter.IsAsking.Should().BeFalse();
    }

    private Task Asked(int count) => Eventually.UntilAsync(() => _target.Asked == count, "the ping is sent");

    private async Task Ask(double answer = 0d, Exception? failure = null)
    {
        _clock.Advance(PingMeter.Interval);
        int before = _target.Asked;
        _meter.Step();
        await this.Asked(before + 1).ConfigureAwait(true);
        if (failure is null)
        {
            _target.Answer(answer);
        }
        else
        {
            _target.Fail(failure);
        }

        await Eventually.UntilAsync(() => !_meter.IsAsking, "the answer is taken").ConfigureAwait(true);
    }

    private sealed class ScriptedTarget : IPingTarget
    {
        private readonly Lock _lock = new();
        private TaskCompletionSource<double>? _pending;
        private int _asked;

        public object? Link { get; set; } = new object();

        public int Asked
        {
            get
            {
                lock (_lock)
                {
                    return _asked;
                }
            }
        }

        public Task<double> PingAsync(object link, CancellationToken ct)
        {
            lock (_lock)
            {
                _pending = new TaskCompletionSource<double>(TaskCreationOptions.RunContinuationsAsynchronously);
                _asked++;
                return _pending.Task;
            }
        }

        public void Answer(double milliseconds) => this.Take().SetResult(milliseconds);

        public void Fail(Exception failure) => this.Take().SetException(failure);

        private TaskCompletionSource<double> Take()
        {
            lock (_lock)
            {
                return _pending!;
            }
        }
    }
}
