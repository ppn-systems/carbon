// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Social;
using Carbon.Infrastructure.Persistence.Caching;
using Carbon.Infrastructure.Persistence.Postgres;
using Carbon.Infrastructure.Persistence.Schema;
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

        switch (provider)
        {
            case DatabaseProvider.Postgres:
                NpgsqlDataSource source = PostgresDataSourceFactory.Create(connectionString);
                return Build(new PostgresDatabase(source), new DatabaseSchema(source), source, sqliteFiles: null);
            case DatabaseProvider.Sqlite:
                SqliteConnectionFactory files = new(connectionString);
                return Build(new SqliteDatabase(files), new DatabaseSchema(files), files, files);
            default:
                throw new ArgumentOutOfRangeException(nameof(provider), provider, "Unsupported database provider.");
        }
    }

    private static PersistenceStores Build(
        SqlDatabase database, DatabaseSchema schema, IDisposable connections, SqliteConnectionFactory? sqliteFiles)
    {
        PersistenceMemoryCache cache = new();
        CachedCharacterStore characters = new(new SqlCharacterStore(database), cache.Cache);
        return new PersistenceStores(cache, connections, sqliteFiles)
        {
            Schema = schema,
            Accounts = new CachedAccountStore(new SqlAccountStore(database), cache.Cache),
            Characters = characters,
            Lives = characters,
            ChunkDeltas = new SqlChunkDeltaStore(database),
            TraderStocks = new SqlTraderStockStore(database),
            BuildPermissions = new SqlBuildPermissionStore(database),
            GameplaySecrets = new SqlGameplaySecretStore(database),
            RememberTokens = new CachedRememberTokenStore(new SqlRememberTokenStore(database), cache.Cache),
            ChatModeration = new SqlChatModerationStore(database),
            Social = new SocialStores(new SqlFriendStore(database), new SqlGuildStore(database), new SqlGuildApplicationStore(database)),
            Bounties = new SqlBountyStore(database),
            Codex = new SqlCodexStore(database),
            TreasureHunts = new SqlTreasureHuntStore(database),
            GuildVault = new SqlGuildVaultStore(database, characters),
            Tower = new SqlTowerStore(database),
            Auction = new SqlAuctionStore(database, characters),
            GuildWar = new SqlGuildWarStore(database),
            FarmPlots = new SqlFarmPlotStore(database),
            WorldRows = new SqlWorldRowsStore(database, characters),
            WorldClocks = new SqlWorldClockStore(database),
            Mail = new SqlMailStore(database, characters),
            Achievements = new SqlAchievementStore(database),
            Rift = new SqlRiftStore(database),
            WorldSettings = new SqlWorldSettingsStore(database),
        };
    }
}
