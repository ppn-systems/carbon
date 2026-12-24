// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;

namespace Carbon.Infrastructure.Persistence.Sqlite;

/// <summary>
/// Opens configured <see cref="SqliteConnection"/> instances with WAL durability and busy timeouts,
/// keeping a sentinel handle open for in-memory test databases so shared memory persists across calls.
/// </summary>
public sealed class SqliteConnectionFactory : IDisposable
{
    private readonly string _connectionString;
    private readonly SqliteConnection? _memoryKeepAlive;
    private int _walInitialized;

    /// <summary>
    /// Initializes a new instance of the <see cref="SqliteConnectionFactory"/> class.
    /// </summary>
    /// <param name="connectionString">SQLite connection string.</param>
    public SqliteConnectionFactory(string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        SqliteConnectionStringBuilder builder = new(connectionString)
        {
            ForeignKeys = true,
        };
        _connectionString = builder.ConnectionString;

        if (connectionString.Contains(":memory:", StringComparison.OrdinalIgnoreCase) ||
            connectionString.Contains("Mode=Memory", StringComparison.OrdinalIgnoreCase))
        {
            _memoryKeepAlive = new SqliteConnection(_connectionString);
            _memoryKeepAlive.Open();
        }
    }

    /// <summary>The configured connection string.</summary>
    internal string ConnectionString => _connectionString;

    /// <summary>
    /// Opens a configured connection asynchronously with WAL mode (applied once per factory) and foreign keys enabled.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>An open <see cref="SqliteConnection"/>.</returns>
    public async Task<SqliteConnection> OpenAsync(CancellationToken ct = default)
    {
        SqliteConnection conn = new(_connectionString);
        await conn.OpenAsync(ct).ConfigureAwait(false);

        SqliteCommand pragma = conn.CreateCommand();
        await using ConfiguredAsyncDisposable pragmaScope = pragma.ConfigureAwait(false);
        bool initializeWal = _memoryKeepAlive is null && Volatile.Read(ref _walInitialized) == 0;
        pragma.CommandText = initializeWal
            ? "PRAGMA journal_mode=WAL; PRAGMA synchronous=NORMAL; PRAGMA busy_timeout=5000;"
            : "PRAGMA synchronous=NORMAL; PRAGMA busy_timeout=5000;";
        _ = await pragma.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        if (initializeWal)
        {
            Volatile.Write(ref _walInitialized, 1);
        }

        return conn;
    }

    /// <inheritdoc/>
    public void Dispose() => _memoryKeepAlive?.Dispose();
}
