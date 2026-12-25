// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Persistence;
using Carbon.Infrastructure.Persistence.Caching;
using Carbon.Infrastructure.Persistence.Postgres;
using Carbon.Infrastructure.Persistence.Sql;
using Carbon.Infrastructure.Persistence.Sqlite;
using Npgsql;

namespace Carbon.Infrastructure.Persistence;

/// <summary>
/// Creates the configured SQLite or PostgreSQL persistence stores wrapped with the shared memory cache.
/// </summary>
public static class PersistenceStoreFactory
{
    /// <summary>
    /// Creates and wires the persistence stores for <paramref name="provider"/> and <paramref name="connectionString"/>.
    /// </summary>
    /// <param name="provider">Database provider.</param>
    /// <param name="connectionString">Provider connection string.</param>
    /// <returns>An owning <see cref="PersistenceStores"/> bundle.</returns>
    public static PersistenceStores Create(DatabaseProvider provider, string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        PersistenceMemoryCache cache = new();
        try
        {
            if (provider == DatabaseProvider.Postgres)
            {
                NpgsqlDataSource postgresSource = PostgresDataSourceFactory.Create(connectionString);
                PostgresDatabase database = new(postgresSource);
                CachedCharacterStore characters = new(new SqlCharacterStore(database), cache.Cache);
                return new PersistenceStores(
                    cache,
                    postgresSource,
                    sqliteFactory: null,
                    new PostgresSchema(postgresSource),
                    new CachedAccountStore(new SqlAccountStore(database), cache.Cache),
                    characters,
                    new SqlChunkDeltaStore(database),
                    new SqlTraderStockStore(database),
                    new SqlBuildPermissionStore(database),
                    new SqlGameplaySecretStore(database),
                    new CachedRememberTokenStore(new SqlRememberTokenStore(database), cache.Cache),
                    new SqlChatModerationStore(database),
                    new SqlSocialStore(database),
                    new SqlBountyStore(database),
                    new SqlCodexStore(database),
                    new SqlTreasureHuntStore(database),
                    new SqlGuildVaultStore(database, characters),
                    new SqlTowerStore(database),
                    new SqlAuctionStore(database, characters),
                    new SqlGuildWarStore(database),
                    new SqlFarmPlotStore(database, characters),
                    new SqlMailStore(database, characters),
                    new SqlAchievementStore(database),
                    new SqlRiftStore(database),
                    new SqlWorldSettingsStore(database));
            }

            if (provider == DatabaseProvider.Sqlite)
            {
                SqliteConnectionFactory sqliteFactory = new(connectionString);
                SqliteDatabase database = new(sqliteFactory);
                CachedCharacterStore characters = new(new SqlCharacterStore(database), cache.Cache);
                return new PersistenceStores(
                    cache,
                    postgresSource: null,
                    sqliteFactory,
                    new SqliteSchema(sqliteFactory),
                    new CachedAccountStore(new SqlAccountStore(database), cache.Cache),
                    characters,
                    new SqlChunkDeltaStore(database),
                    new SqlTraderStockStore(database),
                    new SqlBuildPermissionStore(database),
                    new SqlGameplaySecretStore(database),
                    new CachedRememberTokenStore(new SqlRememberTokenStore(database), cache.Cache),
                    new SqlChatModerationStore(database),
                    new SqlSocialStore(database),
                    new SqlBountyStore(database),
                    new SqlCodexStore(database),
                    new SqlTreasureHuntStore(database),
                    new SqlGuildVaultStore(database, characters),
                    new SqlTowerStore(database),
                    new SqlAuctionStore(database, characters),
                    new SqlGuildWarStore(database),
                    new SqlFarmPlotStore(database, characters),
                    new SqlMailStore(database, characters),
                    new SqlAchievementStore(database),
                    new SqlRiftStore(database),
                    new SqlWorldSettingsStore(database));
            }

            throw new ArgumentOutOfRangeException(nameof(provider), provider, "Unsupported database provider.");
        }
        catch
        {
            cache.Dispose();
            throw;
        }
    }
}
