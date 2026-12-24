// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Auction;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Mail;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Social;
using Carbon.Infrastructure.Persistence.Caching;
using Carbon.Infrastructure.Persistence.Sqlite;
using Npgsql;

namespace Carbon.Infrastructure.Persistence;

/// <summary>
/// Owns the active persistence provider connection pool, memory cache, schema, and repository stores.
/// </summary>
public sealed class PersistenceStores : IDisposable
{
    private readonly PersistenceMemoryCache _cache;
    private readonly NpgsqlDataSource? _postgresSource;
    private readonly SqliteConnectionFactory? _sqliteFactory;

    internal PersistenceStores(
        PersistenceMemoryCache cache,
        NpgsqlDataSource? postgresSource,
        SqliteConnectionFactory? sqliteFactory,
        IDatabaseSchema schema,
        IAccountStore accounts,
        ICharacterStore characters,
        IChunkDeltaStore chunkDeltas,
        ITraderStockStore traderStocks,
        IBuildPermissionStore buildPermissions,
        IGameplaySecretStore gameplaySecrets,
        IRememberTokenStore rememberTokens,
        IChatModerationStore chatModeration,
        ISocialStore social,
        IBountyStore bounties,
        ICodexStore codex,
        ITreasureHuntStore treasure,
        IGuildVaultStore guildVault,
        ITowerStore tower,
        IAuctionStore auction,
        IGuildWarStore guildWar,
        IFarmPlotStore farmPlots,
        IMailStore mail,
        IAchievementStore achievements,
        IRiftStore rift,
        IWorldSettingsStore worldSettings)
    {
        _cache = cache;
        _postgresSource = postgresSource;
        _sqliteFactory = sqliteFactory;
        this.Schema = schema;
        this.Accounts = accounts;
        this.Characters = characters;
        this.ChunkDeltas = chunkDeltas;
        this.TraderStocks = traderStocks;
        this.BuildPermissions = buildPermissions;
        this.GameplaySecrets = gameplaySecrets;
        this.RememberTokens = rememberTokens;
        this.ChatModeration = chatModeration;
        this.Social = social;
        this.Bounties = bounties;
        this.Codex = codex;
        this.TreasureHunts = treasure;
        this.GuildVault = guildVault;
        this.Tower = tower;
        this.Auction = auction;
        this.GuildWar = guildWar;
        this.FarmPlots = farmPlots;
        this.Mail = mail;
        this.Achievements = achievements;
        this.Rift = rift;
        this.WorldSettings = worldSettings;
    }

    /// <summary>Gets the database schema.</summary>
    public IDatabaseSchema Schema { get; }

    /// <summary>Gets the account store.</summary>
    public IAccountStore Accounts { get; }

    /// <summary>Gets the character store.</summary>
    public ICharacterStore Characters { get; }

    /// <summary>Gets the chunk delta store.</summary>
    public IChunkDeltaStore ChunkDeltas { get; }

    /// <summary>Gets the trader stock store.</summary>
    public ITraderStockStore TraderStocks { get; }

    /// <summary>Gets the shared build permission store.</summary>
    public IBuildPermissionStore BuildPermissions { get; }

    /// <summary>Gets the gameplay secret store.</summary>
    public IGameplaySecretStore GameplaySecrets { get; }

    /// <summary>Gets the remember-me token store.</summary>
    public IRememberTokenStore RememberTokens { get; }

    /// <summary>Gets the chat block list and mute store (ADR-058).</summary>
    public IChatModerationStore ChatModeration { get; }

    /// <summary>Gets the friend list and guild store (ADR-060).</summary>
    public ISocialStore Social { get; }

    /// <summary>Gets the daily bounty progress store (ADR-077).</summary>
    public IBountyStore Bounties { get; }

    /// <summary>Gets the Codex &amp; Cosmetic Wardrobe store (ADR-079).</summary>
    public ICodexStore Codex { get; }

    /// <summary>Gets the treasure hunt store (ADR-088).</summary>
    public ITreasureHuntStore TreasureHunts { get; }
    /// <summary>Gets the guild vault store (ADR-085).</summary>
    public IGuildVaultStore GuildVault { get; }

    /// <summary>Gets the challenge tower progress store (ADR-095).</summary>
    public ITowerStore Tower { get; }

    /// <summary>Gets the rift progress store (ADR-106).</summary>
    public IRiftStore Rift { get; }

    /// <summary>Gets the auction house store (ADR-086).</summary>
    public IAuctionStore Auction { get; }

    /// <summary>Gets the guild war result store (ADR-097).</summary>
    public IGuildWarStore GuildWar { get; }

    /// <summary>Gets the farm plot store (ADR-103).</summary>
    public IFarmPlotStore FarmPlots { get; }

    /// <summary>Gets the mail store (ADR-110).</summary>
    public IMailStore Mail { get; }

    /// <summary>Gets the achievement progress store (ADR-108).</summary>
    public IAchievementStore Achievements { get; }

    /// <summary>Gets the store of the world's terrain settings (ADR-128).</summary>
    public IWorldSettingsStore WorldSettings { get; }

    /// <summary>
    /// The file backup of an SQLite database; <see langword="null"/> for PostgreSQL, which <c>pg_dump</c> backs up.
    /// </summary>
    /// <param name="directory">Where the backups go; <see langword="null"/> for <c>backups</c> beside the database.</param>
    /// <param name="keep">How many to keep.</param>
    /// <param name="time">Clock of the file names.</param>
    public SqliteBackup? CreateSqliteBackup(string? directory, int keep, TimeProvider time) =>
        _sqliteFactory is null ? null : new SqliteBackup(_sqliteFactory, directory, keep, time);

    /// <inheritdoc/>
    public void Dispose()
    {
        _cache.Dispose();
        _postgresSource?.Dispose();
        _sqliteFactory?.Dispose();
    }
}
