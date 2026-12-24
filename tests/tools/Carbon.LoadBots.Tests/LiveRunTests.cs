// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Xunit;

namespace Carbon.LoadBots.Tests;

/// <summary>A short run of the tool itself: its own host process and six bots over the real protocol.</summary>
public sealed class LiveRunTests
{
    [Fact]
    public async Task RunAsync_SixBots_EnterPlayReconnectAndMeasureTheHost()
    {
        // One more bot than a server registers from one address, so both ways of getting an account run.
        LoadBotsOptions options = new() { Bots = 6, Seconds = 30, WarmupSeconds = 5, ReconnectSeconds = 7 };
        using CancellationTokenSource timeout = new(System.TimeSpan.FromMinutes(5));

        RunResult result = await LoadRun.RunAsync(options, TextWriter.Null, timeout.Token);

        // Memory is left to the unit tests: a run this short is mostly the server still warming up.
        (result with { Memory = new MemoryGrowth(1L, 1L) }).Failures().Should().BeEmpty(result.Format());
        result.Tally.Registered.Should().Be(5);
        result.Tally.BotsEntered.Should().Be(6);
        result.Tally.Reconnects.Should().BeGreaterThanOrEqualTo(6, "six bots on one address each leave at least once");
        result.Tally.Attacks.Should().BePositive();
        result.Tally.ChatsHeard.Should().BePositive();
        result.Tally.BotsThatSawWalking.Should().Be(6);
        result.Memory.Should().NotBeNull();
        result.Host!.Value.Ticks.Count.Should().BePositive();
        result.Host.Value.BytesSent.Should().BeGreaterThan(result.Host.Value.BytesReceived);
        result.Host.Value.ClosedSessions.Should().Be(result.Tally.ClosedByTool);
    }
}
