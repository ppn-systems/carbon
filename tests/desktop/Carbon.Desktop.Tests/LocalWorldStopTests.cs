// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Abstractions.Singleplayer.Storage;
using Carbon.Desktop.Networking.Singleplayer;
using Carbon.Hosting.Launch.Settings;
using Carbon.Hosting.Lifecycle;
using FluentAssertions;
using Xunit;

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
        LocalHostReadinessProbe.WorldAlreadyOpenExitCode.Should().Be((int)HostExitCode.WorldInUse);
        LocalHostReadinessProbe.WorldOutdatedExitCode.Should().Be((int)HostExitCode.SchemaMismatch);
    }

    [Fact]
    public async Task Stop_OfAHostThatSavedAndEnded_SaysSaved()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using LocalWorld world = this.Running("exit 0");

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

        using LocalWorld world = this.Running($"echo 'Final persistence flush failed' >&2; exit {(int)HostExitCode.SaveFailed}");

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

        using LocalWorld world = this.Running("sleep 8; exit 0");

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

        using LocalWorld world = this.Running("sleep 600", TimeSpan.FromSeconds(1));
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
        using LocalWorld world = new(new PathOptions());

        LocalWorld.HostStopBudget.Should().Be(ShutdownTimeouts.WithoutNotice);
        world.StopTimeout.Should().BeGreaterThan(ShutdownTimeouts.WithoutNotice);
    }

    private LocalWorld Running(string afterInputCloses, TimeSpan? stopTimeout = null)
    {
        LocalWorld world = stopTimeout is { } limit
            ? new LocalWorld(new PathOptions()) { StopTimeout = limit }
            : new LocalWorld(new PathOptions());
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
        LocalHostRun run = world.Adopt(process, _dir);
        run.ErrorDrain = LocalHostReadinessProbe.DrainStreamAsync(process.StandardError, run.StderrTail);
        run.OutputDrain = LocalHostReadinessProbe.DrainStreamAsync(process.StandardOutput, run.StdoutTail);
        return world;
    }
}
