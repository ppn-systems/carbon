// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Lifecycle;
using Carbon.Runtime.Lifecycle.Operations;
using Carbon.Runtime.Lifecycle.Ticking;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Tick statistics, the minute's report, the warnings, the heartbeat and the operator's settings.</summary>
public sealed partial class OperatorStatusTests
{
    private const int TickRate = 30;

    private static void Tick(TickStatistics statistics, ManualClock clock, double milliseconds, double restMilliseconds = -1)
    {
        long started = statistics.Timestamp();
        clock.Advance(TimeSpan.FromMilliseconds(milliseconds));
        statistics.RecordTick(started);
        clock.Advance(TimeSpan.FromMilliseconds(restMilliseconds < 0 ? (1000.0 / TickRate) - milliseconds : restMilliseconds));
    }

    [Fact]
    public void Report_CountsOverruns_AndGivesAverageP99AndMaximum()
    {
        ManualClock clock = new();
        TickStatistics statistics = new(TickRate, clock);
        for (int i = 0; i < 97; i++)
        {
            Tick(statistics, clock, 10);
        }

        Tick(statistics, clock, 33, 0);
        Tick(statistics, clock, 40, 0);
        Tick(statistics, clock, 90, 0);

        TickReport report = statistics.Report();

        report.Count.Should().Be(100);
        report.Overruns.Should().Be(2, "33 ms is inside the 33.3 ms interval; 40 and 90 ms are not");
        report.AverageMs.Should().BeApproximately(11.33, 0.01);
        report.P99Ms.Should().BeApproximately(40, 0.01);
        report.MaxMs.Should().BeApproximately(90, 0.01);
    }

    [Fact]
    public void Report_GivesHowLateTicksStart_AndTheTicksDroppedInTheLastMinute()
    {
        ManualClock clock = new();
        TickStatistics statistics = new(TickRate, clock);
        statistics.RecordLost(7);
        statistics.RecordTick(statistics.Timestamp(), TimeSpan.FromMilliseconds(120));
        statistics.RecordTick(statistics.Timestamp(), TimeSpan.FromMilliseconds(3));
        statistics.RecordLost(2);

        TickReport report = statistics.Report();

        report.Lost.Should().Be(9, "ticks dropped since the last one that ran count too");
        report.LateMaxMs.Should().BeApproximately(120, 0.01);
        report.LateP99Ms.Should().BeApproximately(120, 0.01);
        ListLogger logger = new();
        Reporter(statistics, clock, logger).DescribeStatus()[1].Should()
            .Contain("ticks_lost=9").And.Contain("tick_late_p99=120.00ms").And.Contain("tick_late_max=120.00ms");

        // One tick takes the last two drops with it, and a minute of ticks then passes it.
        for (int i = 0; i <= TickRate * 60; i++)
        {
            Tick(statistics, clock, 1);
        }

        statistics.Report().Lost.Should().Be(0, "the minute has moved past them");
        statistics.Report().LateMaxMs.Should().Be(0);
    }

    [Fact]
    public void Report_CoversOnlyTheLastMinuteOfTicks()
    {
        ManualClock clock = new();
        TickStatistics statistics = new(TickRate, clock);
        Tick(statistics, clock, 500, 0);
        for (int i = 0; i < TickRate * 60; i++)
        {
            Tick(statistics, clock, 2);
        }

        TickReport report = statistics.Report();

        report.Count.Should().Be(TickRate * 60);
        report.MaxMs.Should().BeApproximately(2, 0.01);
        statistics.TotalTicks.Should().Be((TickRate * 60) + 1);
    }

#if !DEBUG
    [Fact]
    public void RecordTick_AllocatesNothing()
    {
        TickStatistics statistics = new(TickRate, new ManualClock());

        AllocationResult window = AllocationProbe.Measure(5_000, warmupIterations: 1_000, _ =>
        {
            statistics.RecordLost(1);
            statistics.RecordTick(statistics.Timestamp(), TimeSpan.FromMilliseconds(1));
        });

        window.Bytes.Should().Be(0, window.ToString());
    }
#endif

    [Fact]
    public void Reporter_LogsOneLineAMinute_WithEveryNumber()
    {
        ManualClock clock = new();
        TickStatistics statistics = new(TickRate, clock);
        ListLogger logger = new();
        ServerStatusReporter reporter = Reporter(statistics, clock, logger);
        statistics.FlushCompleted(TimeSpan.FromMilliseconds(12), succeeded: true);

        for (int second = 0; second < 180; second++)
        {
            clock.Advance(TimeSpan.FromSeconds(1));
            reporter.Step();
        }

        List<string> lines = logger.At(LogLevel.Information);
        lines.Should().HaveCount(3);
        foreach (string name in (string[])["players=3", "connections=4", "tick_avg=", "tick_p99=", "tick_max=", "overruns=", "ticks_lost=", "tick_late_p99=", "tick_late_max=", "last_save_age=60s", "unsaved_characters=2", "unsaved_chunks=5", "unsaved_social=1", "memory="])
        {
            lines[0].Should().Contain(name);
        }
    }

    [Theory]
    [InlineData(TickRate * 10, 15, false)]
    [InlineData(TickRate * 10, 16, true)]
    [InlineData(7, 1, false)]
    [InlineData((TickRate * 10) - 1, (TickRate * 10) - 1, false)]
    public void Reporter_Warns_WhenMoreThanFivePercentOfEnoughTicksOverran_AtMostOnceAMinute(int ticks, int slowTicks, bool warns)
    {
        ManualClock clock = new();
        TickStatistics statistics = new(TickRate, clock);
        ListLogger logger = new();
        ServerStatusReporter reporter = Reporter(statistics, clock, logger);
        for (int i = 0; i < ticks; i++)
        {
            Tick(statistics, clock, i < slowTicks ? 50 : 1, 0);
        }

        reporter.Step();
        clock.Advance(TimeSpan.FromSeconds(59));
        reporter.Step();

        logger.At(LogLevel.Warning).Should().HaveCount(warns ? 1 : 0);
        clock.Advance(TimeSpan.FromSeconds(1));
        reporter.Step();
        logger.At(LogLevel.Warning).Should().HaveCount(warns ? 2 : 0);
    }

    [Fact]
    public void Reporter_Warns_OnceSavesHaveFailedForAMinute_AndNotAfterOneSucceeds()
    {
        ManualClock clock = new();
        TickStatistics statistics = new(TickRate, clock);
        ListLogger logger = new();
        ServerStatusReporter reporter = Reporter(statistics, clock, logger);
        statistics.FlushCompleted(TimeSpan.Zero, succeeded: false);
        clock.Advance(TimeSpan.FromSeconds(30));
        statistics.FlushCompleted(TimeSpan.Zero, succeeded: false);
        clock.Advance(TimeSpan.FromSeconds(29));
        reporter.Step();
        logger.At(LogLevel.Warning).Should().BeEmpty("59 s of failures");

        clock.Advance(TimeSpan.FromSeconds(1));
        reporter.Step();
        logger.At(LogLevel.Warning).Should().ContainSingle();

        statistics.FlushCompleted(TimeSpan.Zero, succeeded: true);
        clock.Advance(TimeSpan.FromSeconds(120));
        reporter.Step();
        logger.At(LogLevel.Warning).Should().ContainSingle();
    }

    [Fact]
    public void Heartbeat_IsWrittenAtMostEveryFiveSeconds_AndOnlyWhileTheWorldTicks()
    {
        ManualClock clock = new();
        TickStatistics statistics = new(TickRate, clock);
        string path = Path.Combine(Path.GetTempPath(), $"carbon-beat-{Guid.NewGuid():N}");
        HeartbeatFile heartbeat = new(statistics, path, new ListLogger(), clock);
        try
        {
            heartbeat.Step();
            File.Exists(path).Should().BeFalse("no tick has run");

            Tick(statistics, clock, 1);
            heartbeat.Step();
            File.ReadAllText(path).Should().Be("1");

            Tick(statistics, clock, 1);
            clock.Advance(TimeSpan.FromSeconds(4));
            heartbeat.Step();
            File.ReadAllText(path).Should().Be("1", "five seconds have not passed");

            clock.Advance(TimeSpan.FromSeconds(1));
            heartbeat.Step();
            File.ReadAllText(path).Should().Be("2");

            File.Delete(path);
            clock.Advance(TimeSpan.FromSeconds(60));
            heartbeat.Step();
            File.Exists(path).Should().BeFalse("the tick counter stands still");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [LinuxAndMacFact]
    public async Task ComposeHealthCheck_PassesOnAFreshHeartbeat_AndFailsOnOneOlderThanThirtySeconds()
    {
        if (OperatingSystem.IsMacOS())
        {
            return; // The image is Linux; macOS stat takes other flags.
        }

        string compose = await File.ReadAllTextAsync(Path.Combine(RepositoryPaths.ConfigDirectory, "..", "..", "deploy", "docker-compose.yml")).ConfigureAwait(true);
        string script = HeartbeatCheck().Match(compose).Groups[1].Value.Replace("$$", "$", StringComparison.Ordinal);
        script.Should().Contain("/tmp/carbon-heartbeat");
        string path = Path.Combine(Path.GetTempPath(), $"carbon-beat-{Guid.NewGuid():N}");
        try
        {
            (await RunAsync(script.Replace("/tmp/carbon-heartbeat", path, StringComparison.Ordinal)).ConfigureAwait(true)).Should().NotBe(0, "there is no file");
            await File.WriteAllTextAsync(path, "1").ConfigureAwait(true);
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddSeconds(-20));
            (await RunAsync(script.Replace("/tmp/carbon-heartbeat", path, StringComparison.Ordinal)).ConfigureAwait(true)).Should().Be(0);
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddSeconds(-40));
            (await RunAsync(script.Replace("/tmp/carbon-heartbeat", path, StringComparison.Ordinal)).ConfigureAwait(true)).Should().NotBe(0);
        }
        finally
        {
            File.Delete(path);
        }

        static async Task<int> RunAsync(string script)
        {
            ProcessStartInfo start = new("/bin/sh") { RedirectStandardError = true };
            start.ArgumentList.Add("-c");
            start.ArgumentList.Add(script);
            using Process process = Process.Start(start)!;
            await Eventually.CompletesAsync(process.WaitForExitAsync(), "the server process exits").ConfigureAwait(false);
            return process.ExitCode;
        }
    }

    [Fact]
    public void Options_ReadTheirDefaults()
    {
        OperationsSettings options = OperationsVariables.Read(_ => null);

        options.LogLevel.Should().Be(LogLevel.Information);
        options.StopNoticeSeconds.Should().Be(0);
        options.BackupInterval.Should().Be(TimeSpan.Zero);
        options.BackupKeep.Should().Be(14);
        options.BackupDirectory.Should().BeNull();
    }

    [Theory]
    [InlineData("CARBON_LOG_LEVEL", "loud")]
    [InlineData("CARBON_LOG_LEVEL", "42")]
    [InlineData("CARBON_STOP_NOTICE_SECONDS", "16")]
    [InlineData("CARBON_STOP_NOTICE_SECONDS", "-1")]
    [InlineData("CARBON_BACKUP_INTERVAL_MINUTES", "soon")]
    [InlineData("CARBON_BACKUP_KEEP", "0")]
    public void Options_RefuseAValueTheyCannotHave(string name, string value)
    {
        Action read = () => OperationsVariables.Read(key => key == name ? value : null);

        read.Should().Throw<InvalidOperationException>().WithMessage($"{name}*");
    }

    [Theory]
    [InlineData("CARBON_LOG_LEVEL")]
    [InlineData("CARBON_STOP_NOTICE_SECONDS")]
    [InlineData("CARBON_BACKUP_DIR")]
    [InlineData("CARBON_BACKUP_INTERVAL_MINUTES")]
    [InlineData("CARBON_BACKUP_KEEP")]
    public void Options_ABlankVariable_IsNotSet(string name)
    {
        OperationsSettings options = OperationsVariables.Read(key => key == name ? "  " : null);

        options.Should().Be(OperationsVariables.Read(_ => null));
    }

    [Fact]
    public void Options_TakeTheLongestStopNoticeAndALogLevel()
    {
        Dictionary<string, string> env = new(StringComparer.Ordinal)
        {
            ["CARBON_STOP_NOTICE_SECONDS"] = 15.ToString(CultureInfo.InvariantCulture),
            ["CARBON_LOG_LEVEL"] = "warning",
        };

        OperationsSettings options = OperationsVariables.Read(env.GetValueOrDefault);

        options.StopNoticeSeconds.Should().Be(15);
        options.LogLevel.Should().Be(LogLevel.Warning);
    }

    private static ServerStatusReporter Reporter(TickStatistics statistics, TimeProvider clock, ILogger logger) =>
        new(statistics, () => 3, () => 4, () => new UnsavedWorldRows(2, 5), () => 1, logger, clock);

    [GeneratedRegex("test: \\[\"CMD-SHELL\", \"(\\[ .*heartbeat.*)\"\\]")]
    private static partial Regex HeartbeatCheck();

    private sealed class ListLogger : ILogger
    {
        private readonly List<(LogLevel Level, string Text)> _lines = [];

        public List<string> At(LogLevel level) => [.. _lines.Where(line => line.Level == level).Select(line => line.Text)];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            _lines.Add((logLevel, formatter(state, exception)));
    }
}
