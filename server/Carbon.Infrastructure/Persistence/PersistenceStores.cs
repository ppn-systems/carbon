// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Auction;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Mail;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Social;
using Carbon.Infrastructure.Persistence.Caching;
using Carbon.Infrastructure.Persistence.Schema;
using Carbon.Infrastructure.Persistence.Sqlite;

namespace Carbon.Infrastructure.Persistence;

/// <summary>
/// Owns the active persistence provider connection pool, memory cache, schema, and repository stores.
/// </summary>
public sealed class PersistenceStores : IDisposable
{
    private readonly PersistenceMemoryCache _cache;
    private readonly IDisposable _connections;
    private readonly SqliteConnectionFactory? _sqliteFiles;

    /// <param name="cache">The memory cache the cached stores share.</param>
    /// <param name="connections">What opens the connections of the chosen database.</param>
    /// <param name="sqliteFiles">The same as <paramref name="connections"/> when the database is a file.</param>
    internal PersistenceStores(PersistenceMemoryCache cache, IDisposable connections, SqliteConnectionFactory? sqliteFiles)
    {
        _cache = cache;
        _connections = connections;
        _sqliteFiles = sqliteFiles;
    }

    /// <summary>Gets the database schema.</summary>
    public required DatabaseSchema Schema { get; init; }

    /// <summary>Gets the account store.</summary>
    public required IAccountStore Accounts { get; init; }

    /// <summary>Gets the character store.</summary>
    public required ICharacterStore Characters { get; init; }

    /// <summary>Gets where the end of a one-life character is written.</summary>
    public required ILifeStore Lives { get; init; }

    /// <summary>Gets the chunk delta store.</summary>
    public required IChunkDeltaStore ChunkDeltas { get; init; }

    /// <summary>Gets the trader stock store.</summary>
    public required ITraderStockStore TraderStocks { get; init; }

    /// <summary>Gets the shared build permission store.</summary>
    public required IBuildPermissionStore BuildPermissions { get; init; }

    /// <summary>Gets the gameplay secret store.</summary>
    public required IGameplaySecretStore GameplaySecrets { get; init; }

    /// <summary>Gets the remember-me token store.</summary>
    public required IRememberTokenStore RememberTokens { get; init; }

    /// <summary>Gets the chat block list and mute store (ADR-058).</summary>
    public required IChatModerationStore ChatModeration { get; init; }

    /// <summary>Gets the friend list and guild store (ADR-060).</summary>
    public required SocialStores Social { get; init; }

    /// <summary>Gets the daily bounty progress store (ADR-077).</summary>
    public required IBountyStore Bounties { get; init; }

    /// <summary>Gets the Codex &amp; Cosmetic Wardrobe store (ADR-079).</summary>
    public required ICodexStore Codex { get; init; }

    /// <summary>Gets the treasure hunt store (ADR-088).</summary>
    public required ITreasureHuntStore TreasureHunts { get; init; }

    /// <summary>Gets the guild vault store (ADR-085).</summary>
    public required IGuildVaultStore GuildVault { get; init; }

    /// <summary>Gets the challenge tower progress store (ADR-095).</summary>
    public required ITowerStore Tower { get; init; }

    /// <summary>Gets the rift progress store (ADR-106).</summary>
    public required IRiftStore Rift { get; init; }

    /// <summary>Gets the auction house store (ADR-086).</summary>
    public required IAuctionStore Auction { get; init; }

    /// <summary>Gets the guild war result store (ADR-097).</summary>
    public required IGuildWarStore GuildWar { get; init; }

    /// <summary>Gets the farm plot store (ADR-103).</summary>
    public required IFarmPlotStore FarmPlots { get; init; }

    /// <summary>Gets the writer of the rows of a world save that belong together.</summary>
    public required IWorldRowsStore WorldRows { get; init; }

    /// <summary>Gets the store of the kept clocks of the worlds (ADR-200).</summary>
    public required IWorldClockStore WorldClocks { get; init; }

    /// <summary>Gets the mail store (ADR-110).</summary>
    public required IMailStore Mail { get; init; }

    /// <summary>Gets the achievement progress store (ADR-108).</summary>
    public required IAchievementStore Achievements { get; init; }

    /// <summary>Gets the store of what the stored worlds grow from (ADR-175 D1).</summary>
    public required IWorldSettingsStore WorldSettings { get; init; }

    /// <summary>
    /// The file backup of an SQLite database; <see langword="null"/> for PostgreSQL, which <c>pg_dump</c> backs up.
    /// </summary>
    /// <param name="directory">Where the backups go; <see langword="null"/> for <c>backups</c> beside the database.</param>
    /// <param name="keep">How many to keep.</param>
    /// <param name="time">Clock of the file names.</param>
    public SqliteBackup? CreateSqliteBackup(string? directory, int keep, TimeProvider time) =>
        _sqliteFiles is null ? null : new SqliteBackup(_sqliteFiles, directory, keep, time);

    /// <inheritdoc/>
    public void Dispose()
    {
        _cache.Dispose();
        _connections.Dispose();
    }
}
