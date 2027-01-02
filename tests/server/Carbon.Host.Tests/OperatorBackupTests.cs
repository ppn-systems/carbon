// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Runtime.Configuration;
using Carbon.Runtime.Lifecycle.Operations;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The database backup: the file it writes, what it removes, and when it runs.</summary>
public sealed class OperatorBackupTests
{
    [Fact]
    public async Task Write_CopiesTheDatabaseIntoAStampedFile_AndKeepsOnlyTheNewest()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("carbon-backup-test-");
        try
        {
            string dbDir = Path.Combine(directory.FullName, "db");
            using CarbonDatabase stores = CarbonDatabase.OpenDirectory(dbDir);
            byte[] secret = await stores.GameplaySecrets.GetOrCreateAsync(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16 });
            ManualClock clock = new(new DateTimeOffset(2026, 12, 24, 10, 0, 0, TimeSpan.Zero));
            DatabaseBackup backup = stores.CreateBackup(directory: null, keep: 2, clock);
            string folder = Path.Combine(dbDir, "backups");
            backup.Directory.Should().Be(folder);
            Directory.CreateDirectory(folder);
            string mine = Path.Combine(folder, "carbon-backup-before-the-update.snap");
            string other = Path.Combine(folder, "notes.txt");
            await File.WriteAllTextAsync(mine, "keep me");
            await File.WriteAllTextAsync(other, "keep me");

            string first = await backup.WriteAsync();
            clock.Advance(TimeSpan.FromSeconds(1));
            string second = await backup.WriteAsync();
            clock.Advance(TimeSpan.FromSeconds(1));
            string third = await backup.WriteAsync();

            Path.GetFileName(first).Should().MatchRegex(@"^carbon-backup-20261224T100000000Z-\d{20}\.snap$");
            Directory.GetFiles(folder).Should().BeEquivalentTo([mine, other, second, third], "no partial file is left and only its own go");
            string restoreDir = Path.Combine(directory.FullName, "restore");
            Directory.CreateDirectory(restoreDir);
            File.Copy(third, Path.Combine(restoreDir, $"snap_{Path.GetFileNameWithoutExtension(third).Split('-')[^1]}.dat"));
            using CarbonDatabase copy = CarbonDatabase.OpenDirectory(restoreDir);
            (await copy.GameplaySecrets.GetOrCreateAsync(new byte[16])).Should().Equal(secret);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task Backup_SavesBeforeItCopies_AndOnlyOneRunsAtATime()
    {
        TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int saved = 0;
        int savedAtCopy = -1;
        DatabaseBackupService service = Service(
            async _ =>
            {
                savedAtCopy = saved;
                await release.Task.ConfigureAwait(false);
                return "/somewhere/carbon-backup-x.db";
            },
            _ =>
            {
                saved++;
                return Task.CompletedTask;
            });

        Task<(bool Ok, string Message)> first = service.BackupAsync();
        (bool ok, string busy) = await service.BackupAsync();
        release.SetResult();
        (bool doneOk, string doneMessage) = await Eventually.CompletesAsync(first, "the first backup ends");

        ok.Should().BeFalse();
        busy.Should().Contain("already being written").And.Contain("đang được ghi");
        savedAtCopy.Should().Be(1);
        doneOk.Should().BeTrue();
        doneMessage.Should().Contain("carbon-backup-x.db").And.Contain("Đã ghi");
        (await service.BackupAsync()).Ok.Should().BeTrue("the first one ended");
    }

    [Fact]
    public async Task Backup_WhenTheSaveFails_WritesNothingAndSaysSo()
    {
        bool copied = false;
        DatabaseBackupService service = Service(
            _ =>
            {
                copied = true;
                return Task.FromResult("x");
            },
            _ => Task.FromException(new IOException("disk")));

        (bool ok, string message) = await service.BackupAsync();

        ok.Should().BeFalse();
        message.Should().Contain("failed");
        copied.Should().BeFalse();
    }

    [Fact]
    public async Task Schedule_WritesOncePerInterval_AndNeverWhenItIsZero()
    {
        ManualClock clock = new();
        int written = 0;
        Task<string> write(System.Threading.CancellationToken _) => Task.FromResult($"{++written}.db");
        DatabaseBackupService off = Service(write, _ => Task.CompletedTask, TimeSpan.Zero, clock);
        DatabaseBackupService hourly = Service(write, _ => Task.CompletedTask, TimeSpan.FromMinutes(60), clock);

        foreach (int minutes in Enumerable.Repeat(1, 125))
        {
            clock.Advance(TimeSpan.FromMinutes(minutes));
            off.Step();
            hourly.Step();
            await Eventually.CompletesAsync(hourly.Running, "the scheduled backup ends");
        }

        written.Should().Be(2);
    }

    private static DatabaseBackupService Service(
        Func<System.Threading.CancellationToken, Task<string>>? write,
        Func<System.Threading.CancellationToken, Task> save,
        TimeSpan interval = default,
        TimeProvider? clock = null) =>
        new(write, save, ServerTexts.Load(), NullLogger.Instance, interval, clock ?? new ManualClock());
}
