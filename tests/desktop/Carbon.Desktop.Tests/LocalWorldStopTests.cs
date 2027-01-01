// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Abstractions.Singleplayer;
using Carbon.App.Abstractions.Singleplayer.Storage;
using Carbon.Runtime.Launch.Settings;
using Carbon.Runtime.Lifecycle;
using FluentAssertions;
using Xunit;
using Carbon.Desktop.LocalWorlds;

namespace Carbon.Desktop.Tests;

/// <summary>
/// What stopping a local world says about its last save. A shell script stands in for the host: it waits for its
/// standard input to close, as the host does, and then ends the way the case needs.
/// </summary>
public sealed class LocalWorldStopTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("carbon-stop-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void ExitCodesTheClientKnows_AreTheHosts()
    {
        LocalServerReadiness.WorldAlreadyOpenExitCode.Should().Be((int)ServerExitCode.WorldInUse);
        LocalServerReadiness.WorldOutdatedExitCode.Should().Be((int)ServerExitCode.SchemaMismatch);
    }

    [Fact]
    public async Task Stop_OfAHostThatSavedAndEnded_SaysSaved()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using ProcessLocalWorld world = this.Running("exit 0");

        LocalWorldStop stop = await world.StopAsync().ConfigureAwait(true);

        stop.Should().Be(new LocalWorldStop(LocalWorldSave.Saved, null));
    }

    [Fact]
    public async Task Stop_OfAHostWhoseSaveFailed_SaysNotSaved_AndKeepsItsLastLines()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using ProcessLocalWorld world = this.Running($"echo 'Final persistence flush failed' >&2; exit {(int)ServerExitCode.SaveFailed}");

        LocalWorldStop stop = await world.StopAsync().ConfigureAwait(true);

        stop.Save.Should().Be(LocalWorldSave.NotSaved);
        stop.OutputPath.Should().Be(Path.Combine(_dir, "host-shutdown.log"));
        string output = await File.ReadAllTextAsync(stop.OutputPath!).ConfigureAwait(true);
        output.Should().Contain("ExitCode=6").And.Contain("Final persistence flush failed");
    }

    [Fact]
    public async Task Stop_OfAHostThatNeedsEightSeconds_WaitsForIt()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using ProcessLocalWorld world = this.Running("sleep 8; exit 0");

        LocalWorldStop stop = await world.StopAsync().ConfigureAwait(true);

        stop.Save.Should().Be(LocalWorldSave.Saved);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Stop_OfAHostThatNeverEnds_KillsItAndSaysSo(bool byDisposing)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using ProcessLocalWorld world = this.Running("sleep 600", TimeSpan.FromSeconds(1));
        string log = Path.Combine(_dir, "host-shutdown.log");

        if (byDisposing)
        {
            await Task.Run(world.Dispose).ConfigureAwait(true); // what closing the application does
        }
        else
        {
            LocalWorldStop stop = await world.StopAsync().ConfigureAwait(true);
            stop.Should().Be(new LocalWorldStop(LocalWorldSave.Killed, log));
        }

        (await File.ReadAllTextAsync(log).ConfigureAwait(true)).Should().StartWith("Killed");
    }

    [Fact]
    public void TheClientWaits_LongerThanTheHostTakesToStop()
    {
        using ProcessLocalWorld world = new(new PathOptions());

        ProcessLocalWorld.HostStopBudget.Should().Be(ShutdownTimeouts.WithoutNotice);
        world.StopTimeout.Should().BeGreaterThan(ShutdownTimeouts.WithoutNotice);
    }

    private ProcessLocalWorld Running(string afterInputCloses, TimeSpan? stopTimeout = null)
    {
        ProcessLocalWorld world = stopTimeout is { } limit
            ? new ProcessLocalWorld(new PathOptions()) { StopTimeout = limit }
            : new ProcessLocalWorld(new PathOptions());
        ProcessStartInfo start = new("/bin/sh")
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        start.ArgumentList.Add("-c");
        start.ArgumentList.Add($"cat > /dev/null; {afterInputCloses}");
        Process process = Process.Start(start)!;
        LocalServerRun run = world.Adopt(process, _dir);
        run.ErrorDrain = LocalServerReadiness.DrainStreamAsync(process.StandardError, run.StderrTail);
        run.OutputDrain = LocalServerReadiness.DrainStreamAsync(process.StandardOutput, run.StdoutTail);
        return world;
    }
}
