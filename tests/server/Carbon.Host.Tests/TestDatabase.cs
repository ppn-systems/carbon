// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Host.Tests;

/// <summary>
/// Test wrapper around <see cref="CarbonDatabase"/>:
/// <see cref="CreateInMemory"/> uses <c>UseVolatileMemory()</c> for fast unit tests with zero disk I/O,
/// while <see cref="Create"/> opens a temporary directory on disk for WAL replay, backup, and lock tests.
/// Disposing closes the database and deletes any temporary directory.
/// </summary>
internal sealed class TestDatabase : IDisposable
{
    private readonly string? _directory;
    private CarbonDatabase _database;
    private string? _brokenTable;
    private string? _brokenOperation;
    private bool _disposed;

    private TestDatabase(CarbonDatabase database, string? directory)
    {
        _database = database;
        _directory = directory;
        this.AttachHook(_database);
    }

    /// <summary>Gets the underlying <see cref="CarbonDatabase"/>.</summary>
    public CarbonDatabase Database => _database;

    /// <summary>Gets the temporary directory path on disk, or <see langword="null"/> when in-memory.</summary>
    public string? Directory => _directory;

    /// <summary>Gets the account store.</summary>
    public AccountStore Accounts => _database.Accounts;

    /// <summary>Gets the character store.</summary>
    public CharacterStore Characters => _database.Characters;

    /// <summary>Gets the remember-me token store.</summary>
    public RememberTokenStore RememberTokens => _database.RememberTokens;

    /// <summary>Gets the auction store.</summary>
    public AuctionStore Auction => _database.Auction;

    /// <summary>Gets the mail store.</summary>
    public MailStore Mail => _database.Mail;

    /// <summary>Gets the guild vault store.</summary>
    public GuildVaultStore GuildVault => _database.GuildVault;

    /// <summary>Gets the social stores.</summary>
    public FriendStore Friends => _database.Friends;

    /// <summary>Gets the guild store.</summary>
    public GuildStore Guilds => _database.Guilds;

    /// <summary>Gets the bounty store.</summary>
    public BountyStore Bounties => _database.Bounties;

    /// <summary>Gets the world rows store.</summary>
    public WorldRowsStore WorldRows => _database.WorldRows;

    /// <summary>Gets the world clock store.</summary>
    public WorldClockStore WorldClocks => _database.WorldClocks;

    /// <summary>Gets the world settings store.</summary>
    public WorldSettingsStore WorldSettings => _database.WorldSettings;

    /// <summary>Creates a zero-disk volatile in-memory database for unit tests.</summary>
    public static TestDatabase CreateInMemory(TimeProvider? time = null) =>
        new(CarbonDatabase.CreateInMemory(time), directory: null);

    /// <summary>Creates a disk-backed database in a fresh temporary directory.</summary>
    public static TestDatabase Create()
    {
        string dir = Path.Combine(Path.GetTempPath(), $"carbon-test-db-{Guid.NewGuid():N}");
        _ = System.IO.Directory.CreateDirectory(dir);
        return new TestDatabase(CarbonDatabase.OpenDirectory(dir), dir);
    }

    /// <summary>Returns the underlying <see cref="CarbonDatabase"/>.</summary>
    public CarbonDatabase Open() => _database;

    /// <summary>Disposes the current <see cref="CarbonDatabase"/> without deleting the directory (used before launching a child host process).</summary>
    public void Close() => _database.Dispose();

    /// <summary>Disposes the current <see cref="CarbonDatabase"/> and reopens it from disk (for WAL/snapshot replay tests).</summary>
    public CarbonDatabase Reopen()
    {
        if (_directory is null)
        {
            throw new InvalidOperationException("Cannot reopen an in-memory TestDatabase from disk.");
        }

        _database.Dispose();
        _database = CarbonDatabase.OpenDirectory(_directory);
        this.AttachHook(_database);
        return _database;
    }

    /// <summary>Injects a write failure whenever <paramref name="table"/> and <paramref name="operation"/> match.</summary>
    public void Break(string table, string operation)
    {
        _brokenTable = table;
        _brokenOperation = operation;
    }

    /// <summary>Clears any injected write failure.</summary>
    public void Repair()
    {
        _brokenTable = null;
        _brokenOperation = null;
    }

    /// <summary>Sets an async gate invoked before writes (for concurrency/overlap tests).</summary>
    public void GateWrites(Func<string, string, CancellationToken, Task>? gate) =>
        _database.AsyncWriteGate = gate;

    private void AttachHook(CarbonDatabase db)
    {
        db.TableBlockHook = (table, operation) =>
        {
            if (_brokenTable is not null &&
                string.Equals(table, _brokenTable, StringComparison.OrdinalIgnoreCase) &&
                (_brokenOperation is null || string.Equals(operation, _brokenOperation, StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidOperationException($"Injected write failure on {table} ({operation}).");
            }
        };
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _database.Dispose();
        if (_directory is not null && System.IO.Directory.Exists(_directory))
        {
            try
            {
                System.IO.Directory.Delete(_directory, recursive: true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
