// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.World.Core.Time;
using Carbon.Application.World.Replication.Chunks;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Audit SA-10: the refused chunk requests are reported once a minute at most, each report with its own count.</summary>
public sealed class ChunkRefusalLogTests
{
    private const ushort TickRate = 30;
    private const ulong Minute = 60UL * TickRate;

    [Fact]
    public void Note_WarnsOnceAMinute_AndStartsTheCountAgain()
    {
        WorldTickClock clock = TestClock.At(100UL);
        WarningLogger logger = new();
        ChunkRefusalLog log = new(logger, clock, TickRate);

        log.NoteLocked(1UL, 4, 0);
        clock.WindTo(100UL + Minute - 1UL);
        log.NoteLocked(1UL, 4, 0);
        logger.Counts.Should().Equal("Refused 1");

        clock.WindTo(100UL + Minute);
        log.NoteLocked(1UL, 4, 0);
        logger.Counts.Should().Equal("Refused 1", "Refused 2");

        clock.WindTo(100UL + (2UL * Minute));
        log.NoteLocked(1UL, 4, 0);
        logger.Counts.Should().Equal("Refused 1", "Refused 2", "Refused 1");
    }

    // Keeps the start of each warning, up to the count.
    private sealed class WarningLogger : ILogger
    {
        public List<string> Counts { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Warning)
            {
                string line = formatter(state, exception);
                this.Counts.Add(line[..line.IndexOf(" chunk", StringComparison.Ordinal)]);
            }
        }
    }
}
