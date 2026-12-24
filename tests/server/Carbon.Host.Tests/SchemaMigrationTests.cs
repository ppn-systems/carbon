// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Infrastructure.Persistence;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The migrations a server runs at start: on an empty database, again, and from two servers at once.</summary>
public sealed class SchemaMigrationTests
{
    [Theory]
    [OnEachProvider]
    public async Task Migrate_EmptyDatabaseThenAgain_AppliesEachMigrationOnce(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = database.Open();

        await stores.Migrator.MigrateAsync().ConfigureAwait(true);
        long first = await database.ScalarAsync("SELECT COUNT(*) FROM schema_migrations;").ConfigureAwait(true);
        await stores.Migrator.MigrateAsync().ConfigureAwait(true);
        long second = await database.ScalarAsync("SELECT COUNT(*) FROM schema_migrations;").ConfigureAwait(true);

        first.Should().BePositive();
        second.Should().Be(first);
        (await database.ScalarAsync("SELECT COUNT(*) FROM schema_migrations WHERE id = '0045_mail';").ConfigureAwait(true)).Should().Be(1);
    }

    [Theory]
    [OnEachProvider]
    public async Task Migrate_TwoServersStartingAtOnce_BothSucceed(DatabaseProvider provider)
    {
        // Several databases, so that the two really do overlap at least once.
        for (int attempt = 0; attempt < 5; attempt++)
        {
            using TestDatabase database = TestDatabase.Create(provider);
            using PersistenceStores one = database.Open();
            using PersistenceStores two = database.Open();
            TaskCompletionSource start = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Task[] servers = [ServerAsync(one, start.Task), ServerAsync(two, start.Task)];

            start.SetResult();
            await Task.WhenAll(servers).ConfigureAwait(true);

            (await database.ScalarAsync("SELECT COUNT(*) FROM schema_migrations WHERE id = '0045_mail';").ConfigureAwait(true)).Should().Be(1);
        }
    }

    private static Task ServerAsync(PersistenceStores server, Task start) => Task.Run(async () =>
    {
        await start.ConfigureAwait(false);
        await server.Migrator.MigrateAsync().ConfigureAwait(false);
    });
}
