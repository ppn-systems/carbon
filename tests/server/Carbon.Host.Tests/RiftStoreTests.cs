// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Infrastructure.Persistence.Sqlite;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The durable half of the rift's level and daily limits (ADR-106 D9, migration 0042).</summary>
public sealed class RiftStoreTests
{
    [Fact]
    public async Task SqliteStore_KeepsProgressOverAReopen_AndNeverGoesBackwards()
    {
        string path = Path.Combine(Path.GetTempPath(), $"carbon-rift-{Guid.NewGuid():N}.db");
        Guid id = Guid.NewGuid();
        try
        {
            using (SqliteConnectionFactory factory = new($"Data Source={path};Pooling=False"))
            {
                await new SqliteSchemaMigrator(factory).MigrateAsync().ConfigureAwait(true);
                SqliteRiftStore store = new(factory);
                (await store.LoadAsync(id).ConfigureAwait(true)).Should().Be(default(RiftProgressRecord));
                await store.SaveAsync(id, new RiftProgressRecord(4, 100, 5)).ConfigureAwait(true);
                await store.SaveAsync(id, new RiftProgressRecord(2, 100, 3)).ConfigureAwait(true);
            }

            using SqliteConnectionFactory reopened = new($"Data Source={path};Pooling=False");
            await new SqliteSchemaMigrator(reopened).MigrateAsync().ConfigureAwait(true);
            SqliteRiftStore again = new(reopened);
            (await again.LoadAsync(id).ConfigureAwait(true)).Should().Be(new RiftProgressRecord(4, 100, 5));

            await again.SaveAsync(id, new RiftProgressRecord(5, 101, 1)).ConfigureAwait(true);
            (await again.LoadAsync(id).ConfigureAwait(true)).Should().Be(new RiftProgressRecord(5, 101, 1), "a new day starts its own count");
        }
        finally
        {
            File.Delete(path);
        }
    }
}
