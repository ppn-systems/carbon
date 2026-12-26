// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Carbon.Host.Lifecycle;
using FluentAssertions;
using Microsoft.Data.Sqlite;

namespace Carbon.Host.Tests;

/// <summary>The real host as an operator runs it: console commands, log lines, the stop notice and a restored backup.</summary>
public sealed partial class OperatorHostProcessTests
{
    [LinuxAndMacFact]
    public async Task ConsoleStatusAndBackup_AnswerOnARunningServer_AndTheRestoredCopyBoots()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("carbon-operator-");
        try
        {
            string database = Path.Combine(directory.FullName, "carbon.db");
            // A zone seven hours from UTC, so a local time stamp cannot pass as a UTC one.
            using HostProcess host = new(directory.FullName, database, new Dictionary<string, string>(StringComparer.Ordinal) { ["TZ"] = "Etc/GMT-7" });
            await host.WaitForAsync("Carbon.Host ready").ConfigureAwait(true);

            await host.TypeAsync("/status").ConfigureAwait(true);
            await host.WaitForAsync("overruns=").ConfigureAwait(true);
            await host.TypeAsync("/backup").ConfigureAwait(true);
            await host.WaitForAsync("Backup written").ConfigureAwait(true);
            await host.TypeAsync("/stop").ConfigureAwait(true);
            await host.WaitForExitAsync().ConfigureAwait(true);

            host.ExitCode.Should().Be(0, host.Log);
            host.Lines.Where(line => line.Contains(": Carbon.Host[", StringComparison.Ordinal))
                .Should().NotBeEmpty().And.OnlyContain(line => UtcStamp().IsMatch(line), "every log line starts with the UTC time");
            DateTimeOffset started = DateTimeOffset.Parse(
                host.Lines.First(line => UtcStamp().IsMatch(line)).Split(' ')[0],
                CultureInfo.InvariantCulture);
            started.Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(10));
            string copy = Directory.GetFiles(Path.Combine(directory.FullName, "backups")).Should().ContainSingle().Subject;

            string restored = Path.Combine(Directory.CreateDirectory(Path.Combine(directory.FullName, "restored")).FullName, "carbon.db");
            File.Copy(copy, restored);
            using HostProcess verify = new(directory.FullName, restored, new Dictionary<string, string>(StringComparer.Ordinal), "--verify-boot");
            await verify.WaitForExitAsync().ConfigureAwait(true);

            verify.ExitCode.Should().Be(0, verify.Log);
            verify.Log.Should().Contain("Boot verification succeeded");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            directory.Delete(recursive: true);
        }
    }

    [LinuxAndMacFact]
    public async Task LogLevel_Warning_DropsTheInformationLines()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("carbon-operator-");
        try
        {
            using HostProcess verify = new(
                directory.FullName,
                Path.Combine(directory.FullName, "carbon.db"),
                new Dictionary<string, string>(StringComparer.Ordinal) { ["CARBON_LOG_LEVEL"] = "Warning" },
                "--verify-boot");
            await verify.WaitForExitAsync().ConfigureAwait(true);

            verify.ExitCode.Should().Be(0, verify.Log);
            verify.Log.Should().NotContain("Boot verification succeeded");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            directory.Delete(recursive: true);
        }
    }

    [LinuxAndMacFact]
    public async Task Sigterm_WithAStopNotice_WarnsFirstAndStillExitsZero()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("carbon-operator-");
        try
        {
            using HostProcess host = new(
                directory.FullName,
                Path.Combine(directory.FullName, "carbon.db"),
                new Dictionary<string, string>(StringComparer.Ordinal) { ["CARBON_STOP_NOTICE_SECONDS"] = "4" });
            await host.WaitForAsync("Carbon.Host ready").ConfigureAwait(true);

            Stopwatch waited = Stopwatch.StartNew();
            await HostSignalShutdownTests.SendSigtermAsync(host.Id).ConfigureAwait(true);
            await host.WaitForExitAsync().ConfigureAwait(true);

            waited.Elapsed.Should().BeGreaterThan(TimeSpan.FromSeconds(3.5), "players get the notice first");
            host.ExitCode.Should().Be(0, host.Log);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            directory.Delete(recursive: true);
        }
    }

    [LinuxAndMacFact]
    public async Task Sigterm_WhileTheHostWaitsForItsWorld_EndsInOrder()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("carbon-operator-");
        try
        {
            string database = Path.Combine(directory.FullName, "carbon.db");
            using FileStream otherGame = new(database + WorldLock.FileSuffix, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            using HostProcess host = new(
                directory.FullName,
                database,
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["CARBON_SINGLEPLAYER"] = "1",
                    ["CARBON_SINGLEPLAYER_SECRET"] = new string('s', 32),
                });
            await host.WaitForAsync("Loaded server configuration").ConfigureAwait(true);

            await HostSignalShutdownTests.SendSigtermAsync(host.Id).ConfigureAwait(true);
            await host.WaitForAsync("Received SIGTERM").ConfigureAwait(true);
            await otherGame.DisposeAsync().ConfigureAwait(true);
            await host.WaitForExitAsync().ConfigureAwait(true);

            host.ExitCode.Should().Be(0, "a signal during the boot is an orderly stop; the host's log:\n{0}", host.Log);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            directory.Delete(recursive: true);
        }
    }

    [GeneratedRegex(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}\.\d{3}Z ")]
    private static partial Regex UtcStamp();
}
