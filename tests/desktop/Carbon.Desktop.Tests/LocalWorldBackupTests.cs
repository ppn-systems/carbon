// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Abstractions.Singleplayer;
using Carbon.App.Abstractions.Singleplayer.Storage;
using Carbon.Runtime.Lifecycle;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Carbon.Desktop.LocalWorlds;

namespace Carbon.Desktop.Tests;

/// <summary>Tests for local world zip backups and automatic backup on stop/exit (prompt 370).</summary>
public sealed class LocalWorldBackupTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("carbon-world-backup-").FullName;

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public void Write_IncludesIniDbAndWal_AndUnpackingElsewhereRestoresThemExactly()
    {
        ManualClock clock = new(new DateTimeOffset(2026, 12, 28, 3, 17, 54, 123, TimeSpan.Zero));
        string worldsDir = Path.Combine(_root, "worlds");
        FileLocalWorldStore store = new(worldsDir, clock);
        LocalWorldEntry world = store.Create("Keep World", 42UL);

        byte[] dbBytes = [1, 2, 3, 4, 5, 6, 7, 8];
        byte[] walBytes = [9, 10, 11, 12, 13, 14, 15, 16];
        _ = Directory.CreateDirectory(world.DatabaseDirectory);
        File.WriteAllBytes(Path.Combine(world.DatabaseDirectory, "snap_000001.dat"), dbBytes);
        File.WriteAllBytes(Path.Combine(world.DatabaseDirectory, "wal_000001.log"), walBytes);
        File.WriteAllBytes(Path.Combine(world.DatabaseDirectory, "pending.tmp"), [99]);
        File.WriteAllText(Path.Combine(world.WorldDirectory, LocalServerShutdown.OutputFileName), "old log");
        string serverBackupDir = Path.Combine(world.WorldDirectory, "backups");
        _ = Directory.CreateDirectory(serverBackupDir);
        File.WriteAllBytes(Path.Combine(serverBackupDir, "server.snap"), [77]);

        LocalWorldBackup backup = new(clock);
        string archivePath = backup.Write(world, automatic: false);

        string expectedDir = Path.Combine(_root, "world-backups", world.Id);
        Path.GetDirectoryName(archivePath).Should().Be(expectedDir);
        Path.GetFileName(archivePath).Should().Be("manual-20261228T031754123Z.zip");
        File.Exists(archivePath).Should().BeTrue();

        string restoredWorldsDir = Path.Combine(_root, "restored-worlds");
        ZipFile.ExtractToDirectory(archivePath, restoredWorldsDir);

        FileLocalWorldStore restoredStore = new(restoredWorldsDir, clock);
        IReadOnlyList<LocalWorldEntry> restoredList = restoredStore.List();
        restoredList.Should().ContainSingle();
        LocalWorldEntry restored = restoredList[0];
        restored.Id.Should().Be(world.Id);
        restored.Name.Should().Be("Keep World");
        restored.Seed.Should().Be(42UL);

        File.ReadAllBytes(Path.Combine(restored.DatabaseDirectory, "snap_000001.dat")).Should().Equal(dbBytes);
        File.ReadAllBytes(Path.Combine(restored.DatabaseDirectory, "wal_000001.log")).Should().Equal(walBytes);
        File.Exists(Path.Combine(restored.DatabaseDirectory, "pending.tmp")).Should().BeFalse();
        File.Exists(Path.Combine(restored.WorldDirectory, LocalServerShutdown.OutputFileName)).Should().BeFalse();
        Directory.Exists(Path.Combine(restored.WorldDirectory, "backups")).Should().BeFalse();
    }

    [Fact]
    public void Write_WhenWorldIsLocked_ThrowsLocalWorldInUseAndLeavesNoFile()
    {
        string worldsDir = Path.Combine(_root, "worlds");
        FileLocalWorldStore store = new(worldsDir);
        LocalWorldEntry world = store.Create("Locked World", 7UL);
        _ = Directory.CreateDirectory(world.DatabaseDirectory);
        File.WriteAllBytes(Path.Combine(world.DatabaseDirectory, "snap_000001.dat"), [1, 2, 3]);

        using FileStream lockFile = new(Path.Combine(world.WorldDirectory, "world.lock"), FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
        LocalWorldBackup backup = new();

        Action act = () => backup.Write(world, automatic: false);

        act.Should().Throw<LocalWorldInUseException>();
        string backupDir = LocalWorldBackup.DirectoryFor(world);
        if (Directory.Exists(backupDir))
        {
            Directory.GetFiles(backupDir).Should().BeEmpty();
        }
    }

    [Fact]
    public void Write_WhenCopyFails_LeavesNoTempOrArchiveFile()
    {
        string worldsDir = Path.Combine(_root, "worlds");
        FileLocalWorldStore store = new(worldsDir);
        LocalWorldEntry world = store.Create("Broken Copy", 9UL);
        string snapPath = Path.Combine(world.DatabaseDirectory, "snap_000001.dat");
        _ = Directory.CreateDirectory(world.DatabaseDirectory);
        File.WriteAllBytes(snapPath, [1, 2, 3]);

        using FileStream exclusiveDb = new(snapPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        LocalWorldBackup backup = new();

        Action act = () => backup.Write(world, automatic: false);

        act.Should().Throw<IOException>();
        string backupDir = LocalWorldBackup.DirectoryFor(world);
        Directory.GetFiles(backupDir).Should().BeEmpty();
    }

    [Fact]
    public void Write_SixthAutomaticBackup_RemovesOldestAutomaticAndKeepsManual_AndDeleteKeepsBackups()
    {
        ManualClock clock = new(new DateTimeOffset(2026, 12, 28, 1, 0, 0, TimeSpan.Zero));
        string worldsDir = Path.Combine(_root, "worlds");
        FileLocalWorldStore store = new(worldsDir, clock);
        LocalWorldEntry world = store.Create("Keep Five", 11UL);
        _ = Directory.CreateDirectory(world.DatabaseDirectory);
        File.WriteAllBytes(Path.Combine(world.DatabaseDirectory, "snap_000001.dat"), [1, 2, 3]);

        LocalWorldBackup backup = new(clock);
        string manual = backup.Write(world, automatic: false);

        List<string> automatic = [];
        for (int i = 0; i < 6; i++)
        {
            clock.Advance(TimeSpan.FromMinutes(1));
            automatic.Add(backup.Write(world, automatic: true));
        }

        string[] remaining = Directory.GetFiles(LocalWorldBackup.DirectoryFor(world));
        remaining.Should().HaveCount(6);
        remaining.Should().Contain(manual);
        remaining.Should().NotContain(automatic[0]);
        foreach (string kept in automatic.Skip(1))
        {
            remaining.Should().Contain(kept);
        }

        store.Delete(world.Id).Should().BeTrue();
        Directory.Exists(world.WorldDirectory).Should().BeFalse();
        Directory.GetFiles(LocalWorldBackup.DirectoryFor(world)).Should().HaveCount(6);
    }

    [Fact]
    public async Task Stop_OfSavedWorld_WritesOneAutomaticBackup_AndDisposeAfterwardsDoesNotDuplicate()
    {
        ManualClock clock = new(new DateTimeOffset(2026, 12, 28, 2, 0, 0, TimeSpan.Zero));
        string worldsDir = Path.Combine(_root, "worlds");
        FileLocalWorldStore store = new(worldsDir, clock);
        LocalWorldEntry world = store.Create("Leave Menu", 21UL);
        _ = Directory.CreateDirectory(world.DatabaseDirectory);
        File.WriteAllBytes(Path.Combine(world.DatabaseDirectory, "snap_000001.dat"), [1, 2, 3]);

        await using ProcessLocalWorld host = this.Running(world, exitCode: 0, clock);
        LocalWorldStop stop = await host.StopAsync().ConfigureAwait(true);

        stop.Save.Should().Be(LocalWorldSave.Saved);
        string backupDir = LocalWorldBackup.DirectoryFor(world);
        Directory.GetFiles(backupDir, "auto-*.zip").Should().ContainSingle();

        clock.Advance(TimeSpan.FromMinutes(1));
        await host.DisposeAsync().ConfigureAwait(true);
        Directory.GetFiles(backupDir, "auto-*.zip").Should().ContainSingle();
    }

    [Fact]
    public async Task DisposeAsync_OfSavedWorld_WritesOneAutomaticBackup_AndDisposeAfterwardsDoesNotDuplicate()
    {
        ManualClock clock = new(new DateTimeOffset(2026, 12, 28, 3, 0, 0, TimeSpan.Zero));
        string worldsDir = Path.Combine(_root, "worlds");
        FileLocalWorldStore store = new(worldsDir, clock);
        LocalWorldEntry world = store.Create("Close App", 22UL);
        _ = Directory.CreateDirectory(world.DatabaseDirectory);
        File.WriteAllBytes(Path.Combine(world.DatabaseDirectory, "snap_000001.dat"), [1, 2, 3]);

        ProcessLocalWorld host = this.Running(world, exitCode: 0, clock);
        await host.DisposeAsync().ConfigureAwait(true);

        string backupDir = LocalWorldBackup.DirectoryFor(world);
        Directory.GetFiles(backupDir, "auto-*.zip").Should().ContainSingle();

        clock.Advance(TimeSpan.FromMinutes(1));
        await host.DisposeAsync().ConfigureAwait(true);
        Directory.GetFiles(backupDir, "auto-*.zip").Should().ContainSingle();
    }

    [Fact]
    public async Task Stop_OfUnsavedOrNeverStartedWorld_WritesNoBackupAndPushesNoneOut()
    {
        ManualClock clock = new(new DateTimeOffset(2026, 12, 28, 4, 0, 0, TimeSpan.Zero));
        string worldsDir = Path.Combine(_root, "worlds");
        FileLocalWorldStore store = new(worldsDir, clock);
        LocalWorldEntry world = store.Create("Unsaved World", 23UL);
        _ = Directory.CreateDirectory(world.DatabaseDirectory);
        File.WriteAllBytes(Path.Combine(world.DatabaseDirectory, "snap_000001.dat"), [1, 2, 3]);

        LocalWorldBackup backup = new(clock);
        string existing = backup.Write(world, automatic: true);

        clock.Advance(TimeSpan.FromMinutes(1));
        ProcessLocalWorld neverStarted = new(new PathOptions(), clock);
        await using (neverStarted.ConfigureAwait(true))
        {
            LocalWorldStop stop = await neverStarted.StopAsync().ConfigureAwait(true);
            stop.Save.Should().Be(LocalWorldSave.Saved);
        }

        clock.Advance(TimeSpan.FromMinutes(1));
        ProcessLocalWorld failedSave = this.Running(world, (int)ServerExitCode.SaveFailed, clock);
        await using (failedSave.ConfigureAwait(true))
        {
            LocalWorldStop stop = await failedSave.StopAsync().ConfigureAwait(true);
            stop.Save.Should().Be(LocalWorldSave.NotSaved);
        }

        string[] files = Directory.GetFiles(LocalWorldBackup.DirectoryFor(world));
        files.Should().ContainSingle().Which.Should().Be(existing);
    }

    private ProcessLocalWorld Running(LocalWorldEntry entry, int exitCode, TimeProvider time)
    {
        ProcessLocalWorld world = new(new PathOptions(), time);
        ProcessStartInfo start = OperatingSystem.IsWindows()
            ? new ProcessStartInfo("cmd.exe")
            {
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            }
            : new ProcessStartInfo("/bin/sh")
            {
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };

        if (OperatingSystem.IsWindows())
        {
            start.ArgumentList.Add("/c");
            start.ArgumentList.Add($"find /v \"\" >nul & exit {exitCode}");
        }
        else
        {
            start.ArgumentList.Add("-c");
            start.ArgumentList.Add($"cat > /dev/null; exit {exitCode}");
        }

        Process process = Process.Start(start)!;
        LocalServerRun run = world.Adopt(process, entry);
        run.ErrorDrain = LocalServerReadiness.DrainStreamAsync(process.StandardError, run.StderrTail);
        run.OutputDrain = LocalServerReadiness.DrainStreamAsync(process.StandardOutput, run.StdoutTail);
        return world;
    }
}
