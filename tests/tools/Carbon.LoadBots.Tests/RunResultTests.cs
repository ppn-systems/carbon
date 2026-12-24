// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Threading.Tasks;
using FluentAssertions;
using Xunit;

namespace Carbon.LoadBots.Tests;

public sealed class RunResultTests
{
    private const long Megabyte = 1024L * 1024L;

    [Fact]
    public void Failures_AHealthyRun_AreNone() => Result().Failures().Should().BeEmpty();

    [Theory]
    [InlineData(120, false)]
    [InlineData(121, true)]
    public void Failures_MemoryGrowth_FailsOnlyAboveTwentyPercent(long finalMegabytes, bool failed)
    {
        RunResult result = Result() with { Memory = new MemoryGrowth(100 * Megabyte, finalMegabytes * Megabyte) };

        (result.Failures().Count > 0).Should().Be(failed);
    }

    [Fact]
    public void Failures_AConnectionTheToolDidNotClose_IsAnUnexpectedDisconnect()
    {
        RunResult result = Result(closedByServer: 2, closedByTool: 1);

        result.UnexpectedDisconnects.Should().Be(1);
        result.Failures().Should().ContainSingle().Which.Should().Contain("disconnect");
    }

    [Fact]
    public void Failures_ADisconnectABotSaw_FailsEvenIfTheServerCountsMatch()
    {
        RunResult result = Result();
        result.Tally.Disconnect();

        result.Failures().Should().ContainSingle().Which.Should().Contain("disconnect");
    }

    [Fact]
    public void Failures_AFailedSignIn_FailsTheRun()
    {
        RunResult result = Result();
        result.Tally.FailSignIn("refused");

        result.Failures().Should().ContainSingle().Which.Should().Contain("sign-in");
        result.Tally.Refusals.Should().Contain(new KeyValuePair<string, int>("refused", 1));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 2)]
    public void UnexpectedDisconnects_AFailedSignIn_IsTakenOffOnlyOnce(bool toolClosedIt, int expected)
    {
        // The server saw three connections end. The tool closed one for a good session and, if the failed sign-in was
        // still open, one for that.
        RunResult result = Result(closedByServer: 3, closedByTool: toolClosedIt ? 2 : 0);
        if (!toolClosedIt)
        {
            result.Tally.FailOnClosedConnection();
        }

        result.Tally.FailSignIn("refused");

        result.UnexpectedDisconnects.Should().Be(expected);
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public void ExitCode_IsZeroOnlyForARunWithoutFailures(bool hostDied, int expected) =>
        Program.ExitCode(Result() with { HostDied = hostDied }).Should().Be(expected);

    [Fact]
    public async Task Main_AHostThatIsNotLoopback_ExitsWithTwo() =>
        (await Program.Main(["--host", "example.com"])).Should().Be(2);

    [Fact]
    public void Failures_ABotThatNeverEntered_FailsTheRun()
    {
        RunResult result = Result();
        result = result with { Options = result.Options with { Bots = 2 } };

        result.Failures().Should().ContainSingle().Which.Should().Contain("1 of 2");
    }

    [Fact]
    public void Failures_AHostThatStopped_FailsTheRun() =>
        (Result() with { HostDied = true }).Failures().Should().ContainSingle();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Failures_ItsOwnHostWithoutFigures_FailsTheRun(bool memoryMissing)
    {
        RunResult result = memoryMissing ? Result() with { Memory = null } : Result() with { Host = null };

        result.Failures().Should().ContainSingle();
    }

    private static RunResult Result(int closedByServer = 1, int closedByTool = 1)
    {
        BotTally tally = new();
        tally.Register();
        tally.Enter(0, again: false);
        for (int i = 0; i < closedByTool; i++)
        {
            tally.Close();
        }

        return new RunResult(
            new LoadBotsOptions { Bots = 1, Seconds = 120, WarmupSeconds = 60 },
            120d,
            tally,
            new MemoryGrowth(100 * Megabyte, 100 * Megabyte),
            new HostReport(default, 1000, 100, closedByServer),
            HostErrors: 0,
            HostDied: false);
    }
}
