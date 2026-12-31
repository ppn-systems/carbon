// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Host.Configuration;
using Carbon.Host.Lifecycle.Operations;
using Carbon.Host.Lifecycle.Shutdown;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>How long a stop may take, and what a backup that runs when it comes is told (ADR-175 D3, D4).</summary>
public sealed partial class StopTimeTests
{
    [Fact]
    public void ComposeFile_GivesTheContainerMoreThanTheLongestStop()
    {
        string compose = File.ReadAllText(Path.Combine(RepositoryPaths.Root, "deploy", "docker-compose.yml"));
        Match grace = GracePeriod().Match(compose);
        grace.Success.Should().BeTrue("the compose file says how long a stop may take");

        TimeSpan given = TimeSpan.FromSeconds(int.Parse(grace.Groups[1].Value, CultureInfo.InvariantCulture));

        given.Should().BeGreaterThan(ShutdownTimeouts.Longest);
        ShutdownTimeouts.Longest.Should().Be(TimeSpan.FromSeconds(55));
    }

    [Fact]
    public async Task Backup_HeldInItsCopyWhileTheServerStops_IsWholeAndSaysSo()
    {
        using CancellationTokenSource stop = new();
        TaskCompletionSource copying = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        RecordingLogger log = new();
        DatabaseBackupService service = new(
            async ct =>
            {
                copying.SetResult();
                await release.Task.WaitAsync(ct).ConfigureAwait(false);
                return "/somewhere/carbon-backup-x.db";
            },
            _ => Task.CompletedTask,
            ServerTexts.Load(),
            log,
            TimeSpan.Zero,
            new ManualClock(),
            stop.Token);

        Task<(bool Ok, string Message)> asked = service.BackupAsync();
        await Eventually.CompletesAsync(copying.Task, "the copy begins").ConfigureAwait(true);
        await stop.CancelAsync().ConfigureAwait(true);
        release.SetResult();
        (bool ok, _) = await Eventually.CompletesAsync(asked, "the backup answers").ConfigureAwait(true);

        ok.Should().BeTrue("a backup that has begun is not cancelled by the stop");
        log.Entries.Should().ContainSingle(entry => entry.Line.Contains("carbon-backup-x.db", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(9)]
    [InlineData(10)]
    public async Task Stop_ABackupThatNeedsMoreThanItsShare_IsWarnedOfAndNoneBeginsAfterIt(int seconds)
    {
        using CancellationTokenSource stop = new();
        TaskCompletionSource copying = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        RecordingLogger log = new();
        TimerClock clock = new(ManualClock.DefaultStart);
        int copies = 0;
        DatabaseBackupService service = new(
            async _ =>
            {
                copies++;
                copying.TrySetResult();
                await release.Task.ConfigureAwait(false);
                return "carbon-backup-x.db";
            },
            _ => Task.CompletedTask,
            ServerTexts.Load(),
            log,
            TimeSpan.Zero,
            clock,
            stop.Token);
        Task<(bool Ok, string Message)> asked = service.BackupAsync();
        await Eventually.CompletesAsync(copying.Task, "the copy begins").ConfigureAwait(true);
        await stop.CancelAsync().ConfigureAwait(true);

        Task finished = service.FinishAsync(ShutdownTimeouts.Backup);
        await clock.NextTimerAsync().ConfigureAwait(true);
        clock.Advance(TimeSpan.FromSeconds(seconds));
        bool gaveUp = seconds >= ShutdownTimeouts.Backup.TotalSeconds;
        if (!gaveUp)
        {
            finished.IsCompleted.Should().BeFalse("the share is not over");
            release.SetResult();
        }

        await Eventually.CompletesAsync(finished, "the stop gives up or the backup ends").ConfigureAwait(true);

        log.Entries.Count(entry => entry.Line.Contains("was not finished", StringComparison.Ordinal)).Should().Be(gaveUp ? 1 : 0);
        (await Eventually.CompletesAsync(service.BackupAsync(), "a backup asked during the stop answers").ConfigureAwait(true)).Ok.Should().BeFalse("none begins once the stop has");
        copies.Should().Be(1);
        release.TrySetResult();
        (await Eventually.CompletesAsync(asked, "the backup that had begun answers").ConfigureAwait(true)).Ok.Should().BeTrue("a copy that has begun is not cancelled");
    }

    [GeneratedRegex(@"stop_grace_period:\s*(\d+)s")]
    private static partial Regex GracePeriod();
}
