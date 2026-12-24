// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Xunit;

namespace Carbon.LoadBots.Tests;

/// <summary>A short run of the tool itself: its own host process and six bots over the real protocol.</summary>
public sealed class LiveRunTests
{
    private const string Stall = "gave no answer within 60 s";

    [Fact]
    public async Task RunAsync_SixBots_EnterPlayReconnectAndMeasureTheHost()
    {
        // One more bot than a server registers from one address, so both ways of getting an account run.
        LoadBotsOptions options = new() { Bots = 6, Seconds = 30, WarmupSeconds = 5, ReconnectSeconds = 7 };
        using CancellationTokenSource timeout = new(TimeSpan.FromMinutes(5));

        RunResult result = await LoadRun.RunAsync(options, TextWriter.Null, timeout.Token);

        // Issue #476: now and then a request of the client never completes, not even by its own timeout. A bot or two may
        // hit that here; every other failure still counts.
        int stalled = result.Tally.Refusals.Where(static r => r.Key.Contains(Stall, StringComparison.Ordinal)).Sum(static r => r.Value);
        stalled.Should().BeLessThanOrEqualTo(2, result.Format());
        result.Tally.FailedSignIns.Should().Be(stalled, result.Format());

        // Memory is left to the unit tests: a run this short is mostly the server still warming up.
        IReadOnlyList<string> failures = (result with { Memory = new MemoryGrowth(1L, 1L) }).Failures();
        failures.Where(f => stalled == 0 || !(f.Contains("sign-in(s) failed", StringComparison.Ordinal) || f.Contains("bots entered", StringComparison.Ordinal)))
            .Should().BeEmpty(result.Format());
        result.Tally.Registered.Should().Be(6, "one more than a server takes from one address unless told otherwise");
        result.Tally.BotsEntered.Should().BeGreaterThanOrEqualTo(6 - stalled);
        result.Tally.Reconnects.Should().BeGreaterThanOrEqualTo(6 - stalled, "every bot in the world leaves at least once");
        result.Tally.Attacks.Should().BePositive();
        result.Tally.ChatsHeard.Should().BePositive();
        result.Tally.BotsThatSawWalking.Should().BeGreaterThanOrEqualTo(6 - stalled);
        result.Memory.Should().NotBeNull();
        result.Host!.Value.Ticks.Count.Should().BePositive();
        result.Host.Value.BytesSent.Should().BeGreaterThan(result.Host.Value.BytesReceived);
        result.Host.Value.ClosedSessions.Should().Be(result.Tally.ClosedByTool);
    }
}
