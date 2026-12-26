// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Host.Configuration;
using Carbon.Host.Lifecycle;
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

        given.Should().BeGreaterThan(StopShares.Longest);
        StopShares.Longest.Should().Be(TimeSpan.FromSeconds(55));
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
            new ManualClock());

        Task<(bool Ok, string Message)> asked = service.BackupAsync(stop.Token);
        await copying.Task.WaitAsync(Eventually.Limit).ConfigureAwait(true);
        await stop.CancelAsync().ConfigureAwait(true);
        release.SetResult();
        (bool ok, _) = await asked.WaitAsync(Eventually.Limit).ConfigureAwait(true);

        ok.Should().BeTrue("a backup that has begun is not cancelled by the stop");
        log.Entries.Should().ContainSingle(entry => entry.Line.Contains("carbon-backup-x.db", StringComparison.Ordinal));
    }

    [GeneratedRegex(@"stop_grace_period:\s*(\d+)s")]
    private static partial Regex GracePeriod();
}
