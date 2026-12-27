// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Forge;
using Carbon.Economy.Series;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>The rule of a series of paid attempts (ADR-197 D2), apart from what is attempted.</summary>
public sealed class AttemptSeriesTests
{
    [Theory]
    [InlineData(1, 999, 999, SeriesStop.CountUsed, 1)]
    [InlineData(10, 999, 999, SeriesStop.CountUsed, 10)]
    [InlineData(100, 999, 999, SeriesStop.CountUsed, 100)]
    [InlineData(10, 4, 99, SeriesStop.ShortOfGold, 4)]
    [InlineData(10, 0, 99, SeriesStop.ShortOfGold, 0)]
    [InlineData(10, 99, 1, SeriesStop.Reached, 1)]
    [InlineData(10, 99, 10, SeriesStop.Reached, 10)]
    [InlineData(4, 4, 99, SeriesStop.CountUsed, 4)]
    public void Run_StopsAtTheFirstOfTheAttemptTheShortageAndTheCount(int limit, int payable, int endsAt, SeriesStop stop, int made)
    {
        Scripted step = new(payable, endsAt);

        AttemptSeries.Run(limit, ref step, out int attempts).Should().Be(stop);

        attempts.Should().Be(made);
        step.Made.Should().Be(made);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Run_WithoutAnAttemptToMake_Throws(int limit)
    {
        Scripted step = new(1, 1);

        Action run = () => AttemptSeries.Run(limit, ref step, out _);

        run.Should().Throw<ArgumentOutOfRangeException>();
    }

    private struct Scripted(int payable, int endsAt) : ISeriesStep
    {
        public int Made { get; private set; }

        public readonly SeriesStop Shortage() => this.Made < payable ? SeriesStop.None : SeriesStop.ShortOfGold;

        public SeriesStop Attempt() => ++this.Made == endsAt ? SeriesStop.Reached : SeriesStop.None;
    }
}
