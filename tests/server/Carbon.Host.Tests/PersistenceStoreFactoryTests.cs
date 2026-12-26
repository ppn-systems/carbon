// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Infrastructure.Persistence;
using Carbon.Infrastructure.Persistence.Schema;
using Carbon.Infrastructure.Persistence.Sql;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Carbon.Host.Tests;

public sealed class PersistenceStoreFactoryTests
{
    [Fact]
    public async Task Create_Sqlite_WiresSchemaAndAllStoresAndRoundTripsData()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-factory-test-{Guid.NewGuid():N}.db");
        try
        {
            using PersistenceStores stores = PersistenceStoreFactory.Create(DatabaseProvider.Sqlite, $"Data Source={dbPath}");
            stores.Schema.Should().BeOfType<DatabaseSchema>();
            stores.CreateSqliteBackup(null, 1, new ManualClock(DateTimeOffset.UnixEpoch)).Should().NotBeNull();
            stores.ChunkDeltas.Should().BeOfType<SqlChunkDeltaStore>();
            stores.TraderStocks.Should().BeOfType<SqlTraderStockStore>();
            stores.BuildPermissions.Should().BeOfType<SqlBuildPermissionStore>();
            stores.GameplaySecrets.Should().BeOfType<SqlGameplaySecretStore>();

            await stores.Schema.EnsureAsync().ConfigureAwait(true);

            byte[] secret = await stores.GameplaySecrets.GetOrCreateAsync(new byte[] { 1, 2, 3, 4 }).ConfigureAwait(true);
            secret.Should().Equal([1, 2, 3, 4]);

            await stores.BuildPermissions.GrantAsync(10UL, 20UL).ConfigureAwait(true);
            (await stores.BuildPermissions.LoadAllAsync().ConfigureAwait(true)).Should().ContainSingle().Which.Should().Be((10UL, 20UL));

            TraderStockRecord sale = new(99L, 12L, [1, 0, 0, 0]);
            await stores.TraderStocks.SaveBatchAsync([sale]).ConfigureAwait(true);
            (await stores.TraderStocks.LoadAllAsync().ConfigureAwait(true)).Should().ContainSingle(s => s.TraderKey == 99L && s.Epoch == 12L);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath))
            {
                File.Delete(dbPath);
            }
        }
    }

    [Fact]
    public void Create_Postgres_WiresPostgresStoresAndDisposesCleanly()
    {
        using PersistenceStores stores = PersistenceStoreFactory.Create(
            DatabaseProvider.Postgres,
            "Host=127.0.0.1;Port=5432;Database=carbon;Username=carbon;Password=carbon");

        stores.Schema.Should().BeOfType<DatabaseSchema>();
        stores.CreateSqliteBackup(null, 1, new ManualClock(DateTimeOffset.UnixEpoch)).Should().BeNull();
        stores.ChunkDeltas.Should().BeOfType<SqlChunkDeltaStore>();
        stores.TraderStocks.Should().BeOfType<SqlTraderStockStore>();
        stores.BuildPermissions.Should().BeOfType<SqlBuildPermissionStore>();
        stores.GameplaySecrets.Should().BeOfType<SqlGameplaySecretStore>();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_EmptyConnectionString_ThrowsArgumentException(string connectionString)
    {
        Action act = () => _ = PersistenceStoreFactory.Create(DatabaseProvider.Sqlite, connectionString);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_UnknownProvider_ThrowsArgumentOutOfRangeException()
    {
        Action act = () => _ = PersistenceStoreFactory.Create((DatabaseProvider)(byte)99, "Data Source=:memory:");
        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
