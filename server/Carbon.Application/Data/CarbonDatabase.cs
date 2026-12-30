// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Application.Data.Stores.Economy;
using Carbon.Application.Data.Stores.Identity;
using Carbon.Application.Data.Stores.Progression;
using Carbon.Application.Data.Stores.Social;
using Carbon.Application.Data.Stores.World;
using Carbon.Application.Social;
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

    /// <summary>Optional test-only hook invoked before a write transaction touches <c>(table, operation)</c>.</summary>
    internal Action<string, string>? BeforeWriteHook { get; set; }

    /// <summary>Optional test-only hook invoked after a write transaction commits <c>(table, operation)</c>.</summary>
    internal Action<string, string>? AfterWriteHook { get; set; }

    /// <summary>Optional test-only async gate invoked before a write transaction commits.</summary>
    internal Func<string, string, CancellationToken, Task>? AsyncWriteGate { get; set; }

    /// <summary>Opens or creates a durable <c>Nalix.Database</c> in <paramref name="directoryPath"/>.</summary>
    public static CarbonDatabase OpenDirectory(string directoryPath, TimeProvider? time = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directoryPath);
        string fullPath = Path.GetFullPath(directoryPath);
        DatabaseGuard.CheckDirectoryBeforeOpen(fullPath);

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
        catch (Exception ex) when (ex is DatabaseSchemaMismatchException or DatabaseCorruptionException)
        {
            dataSource?.Options.CheckpointOnDispose = false;

            throw DatabaseGuard.MapOpenFailure(fullPath, ex);
        }
        finally
        {
            partition?.Dispose();
            dataSource?.Dispose();
            taskManager?.Dispose();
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

    /// <summary>Optional hook for fault-injection tests before any synchronous or asynchronous read executes.</summary>
    internal Action? BeforeReadHook { get; set; }

    /// <summary>Optional tagged hook for fault-injection tests targeting a specific logical read (table, tag).</summary>
    internal Action<string, string>? BeforeTaggedReadHook { get; set; }

    /// <summary>Optional async gate for tests to delay reads.</summary>
    internal Func<CancellationToken, Task>? AsyncReadGate { get; set; }

    internal TResult Read<TResult>(Func<ReadOnlySnapshot, TResult> reader)
    {
        this.ThrowIfDisposed();
        this.BeforeReadHook?.Invoke();
        return _dataSource.Read(reader);
    }

    internal TResult Read<TState, TResult>(TState state, Func<ReadOnlySnapshot, TState, TResult> reader)
    {
        this.ThrowIfDisposed();
        this.BeforeReadHook?.Invoke();
        return _dataSource.Read(state, reader);
    }

    internal TResult ReadDirect<TState, TResult>(TState state, Func<ReadOnlySnapshot, TState, TResult> reader)
    {
        this.ThrowIfDisposed();
        return _dataSource.Read(state, reader);
    }

    internal Task<TResult> ReadAsync<TState, TResult>(
        TState state, Func<ReadOnlySnapshot, TState, TResult> reader, CancellationToken ct = default)
    {
        this.ThrowIfDisposed();
        this.BeforeReadHook?.Invoke();
        if (this.AsyncReadGate is { } gate)
        {
            return this.ReadGatedAsync(gate, state, reader, ct);
        }

        return Task.FromResult(_dataSource.Read(state, reader));
    }

    private async Task<TResult> ReadGatedAsync<TState, TResult>(
        Func<CancellationToken, Task> gate,
        TState state,
        Func<ReadOnlySnapshot, TState, TResult> reader,
        CancellationToken ct)
    {
        await gate(ct).ConfigureAwait(false);
        this.ThrowIfDisposed();
        this.BeforeReadHook?.Invoke();
        return _dataSource.Read(state, reader);
    }

    /// <summary>Optional hook for fault-injection tests to fail specific table/operation writes.</summary>
    internal Action<string, string>? TableBlockHook { get; set; }

    internal Task WriteAsync(string table, string operation, Action<DatabaseTransaction> command, CancellationToken ct = default)
    {
        this.ThrowIfDisposed();
        if (_partition is { } partition)
        {
            return this.WritePartitionAsync(partition, table, operation, command, ct);
        }

        return this.AsyncWriteGate is { } gate
            ? this.WriteInMemoryAsync(gate, table, operation, command, ct)
            : this.WriteInMemorySync(table, operation, command, ct);
    }

    private Task WriteInMemorySync(string table, string operation, Action<DatabaseTransaction> command, CancellationToken ct)
    {
        try
        {
            ct.ThrowIfCancellationRequested();
            this.TableBlockHook?.Invoke(table, operation);
            this.BeforeWriteHook?.Invoke(table, operation);
            _ = _dataSource.ExecuteTransaction(command);
            this.AfterWriteHook?.Invoke(table, operation);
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

    private async Task WriteInMemoryAsync(
        Func<string, string, CancellationToken, Task> gate,
        string table,
        string operation,
        Action<DatabaseTransaction> command,
        CancellationToken ct)
    {
        await gate(table, operation, ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        this.TableBlockHook?.Invoke(table, operation);
        this.BeforeWriteHook?.Invoke(table, operation);
        _ = _dataSource.ExecuteTransaction(command);
        this.AfterWriteHook?.Invoke(table, operation);
    }

    private async Task WritePartitionAsync(
        DatabasePartition partition, string table, string operation, Action<DatabaseTransaction> command, CancellationToken ct)
    {
        if (this.AsyncWriteGate is { } gate)
        {
            await gate(table, operation, ct).ConfigureAwait(false);
        }

        this.TableBlockHook?.Invoke(table, operation);
        this.BeforeWriteHook?.Invoke(table, operation);

        _ = await partition.ExecuteAsync(command, ct).ConfigureAwait(false);
        this.AfterWriteHook?.Invoke(table, operation);
    }

    internal Task WriteAsync<TState>(
        string table, string operation, TState state, Action<DatabaseTransaction, TState> command, CancellationToken ct = default)
    {
        this.ThrowIfDisposed();
        if (_partition is { } partition)
        {
            return this.WritePartitionAsync(partition, table, operation, state, command, ct);
        }

        return this.AsyncWriteGate is { } gate
            ? this.WriteInMemoryAsync(gate, table, operation, state, command, ct)
            : this.WriteInMemorySync(table, operation, state, command, ct);
    }

    private Task WriteInMemorySync<TState>(
        string table, string operation, TState state, Action<DatabaseTransaction, TState> command, CancellationToken ct)
    {
        try
        {
            ct.ThrowIfCancellationRequested();
            this.TableBlockHook?.Invoke(table, operation);
            this.BeforeWriteHook?.Invoke(table, operation);
            _ = _dataSource.ExecuteTransaction(state, command);
            this.AfterWriteHook?.Invoke(table, operation);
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

    private async Task WriteInMemoryAsync<TState>(
        Func<string, string, CancellationToken, Task> gate,
        string table,
        string operation,
        TState state,
        Action<DatabaseTransaction, TState> command,
        CancellationToken ct)
    {
        await gate(table, operation, ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        this.TableBlockHook?.Invoke(table, operation);
        this.BeforeWriteHook?.Invoke(table, operation);
        _ = _dataSource.ExecuteTransaction(state, command);
        this.AfterWriteHook?.Invoke(table, operation);
    }

    private async Task WritePartitionAsync<TState>(
        DatabasePartition partition, string table, string operation, TState state, Action<DatabaseTransaction, TState> command, CancellationToken ct)
    {
        if (this.AsyncWriteGate is { } gate)
        {
            await gate(table, operation, ct).ConfigureAwait(false);
        }

        this.TableBlockHook?.Invoke(table, operation);
        this.BeforeWriteHook?.Invoke(table, operation);

        _ = await partition.ExecuteAsync(state, command, ct).ConfigureAwait(false);
        this.AfterWriteHook?.Invoke(table, operation);
    }

    internal Task<TResult> WriteAsync<TState, TResult>(
        string table, string operation, TState state, Func<DatabaseTransaction, TState, TResult> command, CancellationToken ct = default)
    {
        this.ThrowIfDisposed();
        if (_partition is { } partition)
        {
            return this.WritePartitionAsync(partition, table, operation, state, command, ct);
        }

        return this.AsyncWriteGate is { } gate
            ? this.WriteInMemoryAsync(gate, table, operation, state, command, ct)
            : this.WriteInMemorySync(table, operation, state, command, ct);
    }

    private Task<TResult> WriteInMemorySync<TState, TResult>(
        string table, string operation, TState state, Func<DatabaseTransaction, TState, TResult> command, CancellationToken ct)
    {
        try
        {
            ct.ThrowIfCancellationRequested();
            this.TableBlockHook?.Invoke(table, operation);
            this.BeforeWriteHook?.Invoke(table, operation);
            TResult result = _dataSource.ExecuteTransaction(state, command, out _);
            this.AfterWriteHook?.Invoke(table, operation);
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

    private async Task<TResult> WriteInMemoryAsync<TState, TResult>(
        Func<string, string, CancellationToken, Task> gate,
        string table,
        string operation,
        TState state,
        Func<DatabaseTransaction, TState, TResult> command,
        CancellationToken ct)
    {
        await gate(table, operation, ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        this.TableBlockHook?.Invoke(table, operation);
        this.BeforeWriteHook?.Invoke(table, operation);
        TResult result = _dataSource.ExecuteTransaction(state, command, out _);
        this.AfterWriteHook?.Invoke(table, operation);
        return result;
    }

    private async Task<TResult> WritePartitionAsync<TState, TResult>(
        DatabasePartition partition, string table, string operation, TState state, Func<DatabaseTransaction, TState, TResult> command, CancellationToken ct)
    {
        if (this.AsyncWriteGate is { } gate)
        {
            await gate(table, operation, ct).ConfigureAwait(false);
        }

        this.TableBlockHook?.Invoke(table, operation);
        this.BeforeWriteHook?.Invoke(table, operation);

        (_, TResult result) = await partition.ExecuteAsync(state, command, ct).ConfigureAwait(false);
        this.AfterWriteHook?.Invoke(table, operation);
        return result;
    }

    internal void ThrowIfTableBlocked(string table, string operation) =>
        this.TableBlockHook?.Invoke(table, operation);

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
