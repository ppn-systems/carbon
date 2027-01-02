// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.Data.Stores.Economy;
using Carbon.Application.Data.Stores.Identity;
using Carbon.Application.Data.Stores.Progression;
using Carbon.Application.Data.Stores.Social;
using Carbon.Application.Data.Stores.World;
using Nalix.Database;
using Nalix.Database.Abstractions.Exceptions;
using Nalix.Database.Abstractions.Primitives;
using Nalix.Database.Concurrency;
using Nalix.Database.Options;
using Nalix.Framework.Tasks;

namespace Carbon.Application.Data;

/// <summary>
/// Owns the <c>Nalix.Database</c> engine (<see cref="DatabaseDataSource"/> and <see cref="DatabasePartition"/>) and exposes
/// all server persistence operations directly without intermediate repository interfaces or caches (ADR-218).
/// </summary>
public sealed class CarbonDatabase : IDisposable
{
    // A table with a row rents at least one whole page, and a page of wide rows is large: at the engine's 1024 slots one
    // character costs the room of a thousand. 64 is the smallest the engine takes. The tiered budget and its resident
    // pages are not set, because no table is tiered: the policy belongs to the table and would reach a dedicated server.
    private const int LocalWorldPageSlots = 64;

    private readonly DatabaseDataSource _dataSource;
    private readonly DatabasePartition? _partition;
    private readonly TaskManager? _ownedTaskManager;
    private int _disposed;

    private CarbonDatabase(
        DatabaseDataSource dataSource,
        DatabasePartition? partition,
        TaskManager? ownedTaskManager,
        string? directoryPath)
    {
        _dataSource = dataSource;
        _partition = partition;
        _ownedTaskManager = ownedTaskManager;
        this.DirectoryPath = directoryPath;

        this.Accounts = new AccountStore(this);
        this.Characters = new CharacterStore(this);
        this.RememberTokens = new RememberTokenStore(this);
        this.ChunkDeltas = new ChunkDeltaStore(this);
        this.FarmPlots = new FarmPlotStore(this);
        this.TraderStocks = new TraderStockStore(this);
        this.BuildPermissions = new BuildPermissionStore(this);
        this.GameplaySecrets = new GameplaySecretStore(this);
        this.ChatModeration = new ChatModerationStore(this);
        this.Friends = new FriendStore(this);
        this.Guilds = new GuildStore(this);
        this.GuildApplications = new GuildApplicationStore(this);
        this.Social = new SocialStores(this.Friends, this.Guilds, this.GuildApplications);
        this.GuildVault = new GuildVaultStore(this);
        this.GuildWar = new GuildWarStore(this);
        this.Auction = new AuctionStore(this);
        this.Bounties = new BountyStore(this);
        this.Codex = new CodexStore(this);
        this.TreasureHunts = new TreasureHuntStore(this);
        this.Tower = new TowerStore(this);
        this.Rift = new RiftStore(this);
        this.Achievements = new AchievementStore(this);
        this.Mail = new MailStore(this);
        this.WorldRows = new WorldRowsStore(this);
        this.WorldClocks = new WorldClockStore(this);
        this.WorldSettings = new WorldSettingsStore(this);
    }

    /// <summary>Gets the directory path on disk, or <see langword="null"/> for an in-memory database.</summary>
    public string? DirectoryPath { get; }

    /// <summary>Gets the account store.</summary>
    public AccountStore Accounts { get; }

    /// <summary>Gets the character and one-life store.</summary>
    public CharacterStore Characters { get; }

    /// <summary>Gets the remember-me token store.</summary>
    public RememberTokenStore RememberTokens { get; }

    /// <summary>Gets the chunk delta store.</summary>
    public ChunkDeltaStore ChunkDeltas { get; }

    /// <summary>Gets the farm plot store.</summary>
    public FarmPlotStore FarmPlots { get; }

    /// <summary>Gets the trader stock store.</summary>
    public TraderStockStore TraderStocks { get; }

    /// <summary>Gets the build permission store.</summary>
    public BuildPermissionStore BuildPermissions { get; }

    /// <summary>Gets the gameplay secret store.</summary>
    public GameplaySecretStore GameplaySecrets { get; }

    /// <summary>Gets the chat moderation store.</summary>
    public ChatModerationStore ChatModeration { get; }

    /// <summary>Gets the friend list store.</summary>
    public FriendStore Friends { get; }

    /// <summary>Gets the guild store.</summary>
    public GuildStore Guilds { get; }

    /// <summary>Gets the guild application store.</summary>
    public GuildApplicationStore GuildApplications { get; }

    /// <summary>Gets the grouped social stores (friends, guilds, applications).</summary>
    public SocialStores Social { get; }

    /// <summary>Gets the guild vault store.</summary>
    public GuildVaultStore GuildVault { get; }

    /// <summary>Gets the guild war result store.</summary>
    public GuildWarStore GuildWar { get; }

    /// <summary>Gets the auction house store.</summary>
    public AuctionStore Auction { get; }

    /// <summary>Gets the daily bounty store.</summary>
    public BountyStore Bounties { get; }

    /// <summary>Gets the codex store.</summary>
    public CodexStore Codex { get; }

    /// <summary>Gets the treasure hunt store.</summary>
    public TreasureHuntStore TreasureHunts { get; }

    /// <summary>Gets the challenge tower store.</summary>
    public TowerStore Tower { get; }

    /// <summary>Gets the rift progress store.</summary>
    public RiftStore Rift { get; }

    /// <summary>Gets the achievement store.</summary>
    public AchievementStore Achievements { get; }

    /// <summary>Gets the mail store.</summary>
    public MailStore Mail { get; }

    /// <summary>Gets the atomic world-rows save store.</summary>
    public WorldRowsStore WorldRows { get; }

    /// <summary>Gets the world clock store.</summary>
    public WorldClockStore WorldClocks { get; }

    /// <summary>Gets the world settings store.</summary>
    public WorldSettingsStore WorldSettings { get; }

    /// <summary>Gets the slots of a page of the opened database.</summary>
    internal int PageSlotCapacity => _dataSource.Options.PageSlotCapacity;

    /// <summary>Opens or creates a durable <c>Nalix.Database</c> in <paramref name="directoryPath"/>.</summary>
    public static CarbonDatabase OpenDirectory(
        string directoryPath, TimeProvider? time = null, DatabaseMemory memory = DatabaseMemory.DedicatedServer)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directoryPath);
        string fullPath = Path.GetFullPath(directoryPath);
        DatabaseGuard.CheckDirectoryBeforeOpen(fullPath);
        bool wasLocked = DatabaseGuard.HasLockFile(fullPath);
        bool refused = false;

        DatabaseDataSource? dataSource = null;
        DatabasePartition? partition = null;
        TaskManager? taskManager = null;
        try
        {
            DatabaseDataSourceBuilder builder = new();
            CarbonDatabaseContext.ConfigureTables(builder);
            _ = builder.UseDirectory(fullPath).UseTimeProvider(time ?? TimeProvider.System).Configure(static opts =>
            {
                opts.SyncMode = WalSyncMode.FlushPerCommit;
                opts.AllowAutomaticSchemaUpgrade = false;
                opts.AutoMigrateOnStartup = false;
                opts.CompressSnapshots = true;
                opts.RetainedSnapshotCount = 2;
                opts.CheckpointOnDispose = true;
                opts.AutoCheckpointIntervalSeconds = 300;
            });
            if (memory == DatabaseMemory.LocalWorld)
            {
                _ = builder.Configure(static opts => opts.PageSlotCapacity = LocalWorldPageSlots);
            }

            dataSource = builder.Build();
            DatabaseGuard.EnsureVersion(dataSource, fullPath);
            taskManager = new TaskManager();
            partition = new DatabasePartition(dataSource, taskManager);
            CarbonDatabase database = new(dataSource, partition, taskManager, fullPath);
            dataSource = null;
            partition = null;
            taskManager = null;
            return database;
        }
        catch (SchemaVersionException)
        {
            refused = true;
            throw;
        }
        catch (Exception ex) when (ex is DatabaseSchemaMismatchException or DatabaseCorruptionException)
        {
            dataSource?.Options.CheckpointOnDispose = false;
            refused = true;

            throw DatabaseGuard.MapOpenFailure(fullPath, ex);
        }
        finally
        {
            partition?.Dispose();
            dataSource?.Dispose();
            taskManager?.Dispose();
            if (refused && !wasLocked)
            {
                DatabaseGuard.RemoveLockFile(fullPath);
            }
        }
    }

    /// <summary>Creates a fast, zero-disk volatile in-memory database for unit tests.</summary>
    public static CarbonDatabase CreateInMemory(TimeProvider? time = null)
    {
        DatabaseDataSource? dataSource = null;
        try
        {
            DatabaseDataSourceBuilder builder = new();
            CarbonDatabaseContext.ConfigureTables(builder);
            _ = builder.UseVolatileMemory().UseTimeProvider(time ?? TimeProvider.System).Configure(static opts =>
            {
                opts.AllowAutomaticSchemaUpgrade = false;
                opts.AutoMigrateOnStartup = false;
            });

            dataSource = builder.Build();
            DatabaseGuard.EnsureVersion(dataSource, ":memory:");
            CarbonDatabase database = new(dataSource, partition: null, ownedTaskManager: null, directoryPath: null);
            dataSource = null;
            return database;
        }
        finally
        {
            dataSource?.Dispose();
        }
    }

    /// <summary>Creates a <see cref="DatabaseBackup"/> writer for this database when backed by a directory.</summary>
    public DatabaseBackup CreateBackup(string? directory, int keep, TimeProvider time) =>
        new(this, directory, keep, time);

    /// <summary>Captures a streaming LZ4 checkpoint snapshot at the current LSN.</summary>
    internal LogSequenceNumber CreateSnapshot(bool pruneWalSegments = true) =>
        _dataSource.CreateSnapshot(pruneWalSegments);

    internal TResult Read<TResult>(Func<ReadOnlySnapshot, TResult> reader)
    {
        this.ThrowIfDisposed();
        return _dataSource.Read(reader);
    }

    internal TResult Read<TState, TResult>(TState state, Func<ReadOnlySnapshot, TState, TResult> reader)
    {
        this.ThrowIfDisposed();
        return _dataSource.Read(state, reader);
    }

    internal Task<TResult> ReadAsync<TState, TResult>(
        TState state, Func<ReadOnlySnapshot, TState, TResult> reader, CancellationToken ct = default)
    {
        this.ThrowIfDisposed();
        return ct.IsCancellationRequested
            ? Task.FromCanceled<TResult>(ct)
            : Task.FromResult(_dataSource.Read(state, reader));
    }

    internal Task WriteAsync(Action<DatabaseTransaction> command, CancellationToken ct = default)
    {
        this.ThrowIfDisposed();
        return _partition is { } partition
            ? this.WritePartitionAsync(partition, command, ct)
            : this.WriteInMemorySyncAsync(command, ct);
    }

    private Task WriteInMemorySyncAsync(Action<DatabaseTransaction> command, CancellationToken ct)
    {
        try
        {
            ct.ThrowIfCancellationRequested();
            _ = _dataSource.ExecuteTransaction(command);
            return Task.CompletedTask;
        }
        catch (OperationCanceledException oce) when (oce.CancellationToken == ct)
        {
            return Task.FromCanceled(ct);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return Task.FromException(ex);
        }
    }

    private async Task WritePartitionAsync(
        DatabasePartition partition, Action<DatabaseTransaction> command, CancellationToken ct) =>
        _ = await partition.ExecuteAsync(command, ct).ConfigureAwait(false);

    internal Task WriteAsync<TState>(
        TState state, Action<DatabaseTransaction, TState> command, CancellationToken ct = default)
    {
        this.ThrowIfDisposed();
        return _partition is { } partition
            ? this.WritePartitionAsync(partition, state, command, ct)
            : this.WriteInMemorySyncAsync(state, command, ct);
    }

    private Task WriteInMemorySyncAsync<TState>(
        TState state, Action<DatabaseTransaction, TState> command, CancellationToken ct)
    {
        try
        {
            ct.ThrowIfCancellationRequested();
            _ = _dataSource.ExecuteTransaction(state, command);
            return Task.CompletedTask;
        }
        catch (OperationCanceledException oce) when (oce.CancellationToken == ct)
        {
            return Task.FromCanceled(ct);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return Task.FromException(ex);
        }
    }

    private async Task WritePartitionAsync<TState>(
        DatabasePartition partition, TState state, Action<DatabaseTransaction, TState> command, CancellationToken ct) =>
        _ = await partition.ExecuteAsync(state, command, ct).ConfigureAwait(false);

    internal Task<TResult> WriteAsync<TState, TResult>(
        TState state, Func<DatabaseTransaction, TState, TResult> command, CancellationToken ct = default)
    {
        this.ThrowIfDisposed();
        return _partition is { } partition
            ? this.WritePartitionAsync(partition, state, command, ct)
            : this.WriteInMemorySyncAsync(state, command, ct);
    }

    private Task<TResult> WriteInMemorySyncAsync<TState, TResult>(
        TState state, Func<DatabaseTransaction, TState, TResult> command, CancellationToken ct)
    {
        try
        {
            ct.ThrowIfCancellationRequested();
            TResult result = _dataSource.ExecuteTransaction(state, command, out _);
            return Task.FromResult(result);
        }
        catch (OperationCanceledException oce) when (oce.CancellationToken == ct)
        {
            return Task.FromCanceled<TResult>(ct);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return Task.FromException<TResult>(ex);
        }
    }

    private async Task<TResult> WritePartitionAsync<TState, TResult>(
        DatabasePartition partition, TState state, Func<DatabaseTransaction, TState, TResult> command, CancellationToken ct)
    {
        (_, TResult result) = await partition.ExecuteAsync(state, command, ct).ConfigureAwait(false);
        return result;
    }

    private void ThrowIfDisposed() =>
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _partition?.Dispose();
        _dataSource.Dispose();
        _ownedTaskManager?.Dispose();
    }
}
