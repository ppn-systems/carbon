// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Host.Configuration;
using Carbon.Host.Lifecycle;
using Carbon.Infrastructure.Persistence;
using Carbon.Infrastructure.Persistence.Sqlite;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Data.Sqlite;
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
            string database = Path.Combine(directory.FullName, "world.db");
            using PersistenceStores stores = PersistenceStoreFactory.Create(DatabaseProvider.Sqlite, "Data Source=" + database);
            await stores.Schema.EnsureAsync();
            byte[] secret = await stores.GameplaySecrets.GetOrCreateAsync(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16 });
            ManualClock clock = new(new DateTimeOffset(2026, 12, 24, 10, 0, 0, TimeSpan.Zero));
            SqliteBackup backup = stores.CreateSqliteBackup(directory: null, keep: 2, clock)!;
            string folder = Path.Combine(directory.FullName, "backups");
            backup.Directory.Should().Be(folder);
            Directory.CreateDirectory(folder);
            string mine = Path.Combine(folder, "carbon-backup-before-the-update.db");
            string other = Path.Combine(folder, "notes.txt");
            await File.WriteAllTextAsync(mine, "keep me");
            await File.WriteAllTextAsync(other, "keep me");

            string first = await backup.WriteAsync();
            clock.Advance(TimeSpan.FromSeconds(1));
            string second = await backup.WriteAsync();
            clock.Advance(TimeSpan.FromSeconds(1));
            string third = await backup.WriteAsync();

            Path.GetFileName(first).Should().Be("carbon-backup-20261224T100000000Z.db");
            Directory.GetFiles(folder).Should().BeEquivalentTo([mine, other, second, third], "no partial file is left and only its own go");
            using PersistenceStores copy = PersistenceStoreFactory.Create(DatabaseProvider.Sqlite, "Data Source=" + third);
            await copy.Schema.EnsureAsync();
            (await copy.GameplaySecrets.GetOrCreateAsync(new byte[16])).Should().Equal(secret);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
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
    public async Task Backup_OfPostgres_AsksForPgDump()
    {
        using PersistenceStores stores = PersistenceStoreFactory.Create(DatabaseProvider.Postgres, "Host=127.0.0.1;Database=carbon;Username=carbon");
        stores.CreateSqliteBackup(null, 14, new ManualClock()).Should().BeNull();

        (bool ok, string message) = await Service(write: null, _ => Task.CompletedTask).BackupAsync();

        ok.Should().BeFalse();
        message.Should().Contain("pg_dump");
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
            await Eventually.CompletesAsync(hourly.Scheduled, "the scheduled backup ends");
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
