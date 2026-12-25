// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Carbon.Testing;
using Carbon.Host.Lifecycle;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The real host as an operator runs it: console commands, log lines, the stop notice and a restored backup.</summary>
[Collection(PacketRegistryTestGroup.Name)]
public sealed partial class OperatorHostProcessTests
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(90);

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

    private sealed class HostProcess : IDisposable
    {
        private readonly Process _process = new();
        private readonly ConcurrentQueue<string> _lines = new();

        public HostProcess(string directory, string database, IReadOnlyDictionary<string, string> environment, params string[] args)
        {
            HostSignalShutdownTests.Configure(_process.StartInfo, directory, database, HostSignalShutdownTests.FreeTcpPort());
            foreach ((string name, string value) in environment)
            {
                _process.StartInfo.Environment[name] = value;
            }

            foreach (string arg in args)
            {
                _process.StartInfo.ArgumentList.Add(arg);
            }

            _process.OutputDataReceived += (_, e) => this.Record(e.Data);
            _process.ErrorDataReceived += (_, e) => this.Record(e.Data);
            _ = _process.Start();
            _process.BeginOutputReadLine();
            _process.BeginErrorReadLine();
        }

        public int Id => _process.Id;

        public int ExitCode => _process.ExitCode;

        public IReadOnlyList<string> Lines => [.. _lines];

        public string Log => string.Join('\n', _lines);

        public async Task WaitForAsync(string text)
        {
            bool Logged() => _lines.Any(line => line.Contains(text, StringComparison.Ordinal));
            _ = await Eventually.HoldsAsync(() => Logged() || _process.HasExited, pauseMilliseconds: 50, limit: s_timeout).ConfigureAwait(true);
            Logged().Should().BeTrue("the host must write '{0}'; its log:\n{1}", text, this.Log);
        }

        public async Task TypeAsync(string command)
        {
            await _process.StandardInput.WriteLineAsync(command).ConfigureAwait(false);
            await _process.StandardInput.FlushAsync().ConfigureAwait(false);
        }

        public Task WaitForExitAsync() => _process.WaitForExitAsync().WaitAsync(s_timeout);

        public void Dispose()
        {
            if (!_process.HasExited)
            {
                _process.Kill(entireProcessTree: true);
                _process.WaitForExit();
            }

            _process.Dispose();
        }

        private void Record(string? line)
        {
            if (line is not null)
            {
                _lines.Enqueue(line);
            }
        }
    }
}
