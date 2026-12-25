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
                CachedCharacterStore characters = new(new PostgresCharacterStore(postgresSource), cache.Cache);
                return new PersistenceStores(
                    cache,
                    postgresSource,
                    sqliteFactory: null,
                    new PostgresSchema(postgresSource),
                    new CachedAccountStore(new PostgresAccountStore(postgresSource), cache.Cache),
                    characters,
                    new PostgresChunkDeltaStore(postgresSource),
                    new PostgresTraderStockStore(postgresSource),
                    new PostgresBuildPermissionStore(postgresSource),
                    new PostgresGameplaySecretStore(postgresSource),
                    new CachedRememberTokenStore(new PostgresRememberTokenStore(postgresSource), cache.Cache),
                    new PostgresChatModerationStore(postgresSource),
                    new PostgresSocialStore(postgresSource),
                    new PostgresBountyStore(postgresSource),
                    new PostgresCodexStore(postgresSource),
                    new PostgresTreasureHuntStore(postgresSource),
                    new CachedGuildVaultStore(new PostgresGuildVaultStore(postgresSource), characters),
                    new PostgresTowerStore(postgresSource),
                    new CachedAuctionStore(new PostgresAuctionStore(postgresSource), characters),
                    new PostgresGuildWarStore(postgresSource),
                    new CachedFarmPlotStore(new PostgresFarmPlotStore(postgresSource), characters),
                    new CachedMailStore(new SqlMailStore(database), characters),
                    new PostgresAchievementStore(postgresSource),
                    new PostgresRiftStore(postgresSource),
                    new PostgresWorldSettingsStore(postgresSource));
            }

            if (provider == DatabaseProvider.Sqlite)
            {
                SqliteConnectionFactory sqliteFactory = new(connectionString);
                SqliteDatabase database = new(sqliteFactory);
                CachedCharacterStore characters = new(new SqliteCharacterStore(sqliteFactory), cache.Cache);
                return new PersistenceStores(
                    cache,
                    postgresSource: null,
                    sqliteFactory,
                    new SqliteSchema(sqliteFactory),
                    new CachedAccountStore(new SqliteAccountStore(sqliteFactory), cache.Cache),
                    characters,
                    new SqliteChunkDeltaStore(sqliteFactory),
                    new SqliteTraderStockStore(sqliteFactory),
                    new SqliteBuildPermissionStore(sqliteFactory),
                    new SqliteGameplaySecretStore(sqliteFactory),
                    new CachedRememberTokenStore(new SqliteRememberTokenStore(sqliteFactory), cache.Cache),
                    new SqliteChatModerationStore(sqliteFactory),
                    new SqliteSocialStore(sqliteFactory),
                    new SqliteBountyStore(sqliteFactory),
                    new SqliteCodexStore(sqliteFactory),
                    new SqliteTreasureHuntStore(sqliteFactory),
                    new CachedGuildVaultStore(new SqliteGuildVaultStore(sqliteFactory), characters),
                    new SqliteTowerStore(sqliteFactory),
                    new CachedAuctionStore(new SqliteAuctionStore(sqliteFactory), characters),
                    new SqliteGuildWarStore(sqliteFactory),
                    new CachedFarmPlotStore(new SqliteFarmPlotStore(sqliteFactory), characters),
                    new CachedMailStore(new SqlMailStore(database), characters),
                    new SqliteAchievementStore(sqliteFactory),
                    new SqliteRiftStore(sqliteFactory),
                    new SqliteWorldSettingsStore(sqliteFactory));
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
