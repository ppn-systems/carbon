// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Microsoft.Data.Sqlite;

namespace Carbon.Infrastructure.Persistence.Sqlite;

/// <summary>SQLite store of shared building and door access grants (<c>build_permissions</c>, ADR-046 D3).</summary>
public sealed class SqliteBuildPermissionRepository : IBuildPermissionRepository
{
    private const string LoadAllSql = "SELECT owner_id, guest_id FROM build_permissions;";

    private const string GrantSql = """
        INSERT INTO build_permissions (owner_id, guest_id, updated_at_utc)
        VALUES (@owner, @guest, @updated)
        ON CONFLICT (owner_id, guest_id) DO UPDATE
        SET updated_at_utc = excluded.updated_at_utc;
        """;

    private const string RevokeSql = "DELETE FROM build_permissions WHERE owner_id = @owner AND guest_id = @guest;";

    private readonly SqliteConnectionFactory _factory;

    /// <summary>Initializes a new instance of the <see cref="SqliteBuildPermissionRepository"/> class.</summary>
    public SqliteBuildPermissionRepository(SqliteConnectionFactory factory) =>
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));

    /// <inheritdoc/>
    public async Task<IReadOnlyList<(ulong OwnerId, ulong GuestId)>> LoadAllAsync(CancellationToken ct = default)
    {
        SqliteConnection conn = await _factory.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        SqliteCommand cmd = new(LoadAllSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        List<(ulong OwnerId, ulong GuestId)> results = [];
        SqliteDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            ulong ownerId = unchecked((ulong)reader.GetInt64(0));
            ulong guestId = unchecked((ulong)reader.GetInt64(1));
            results.Add((ownerId, guestId));
        }

        return results;
    }

    /// <inheritdoc/>
    public async Task GrantAsync(ulong ownerId, ulong guestId, CancellationToken ct = default)
    {
        SqliteConnection conn = await _factory.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        SqliteCommand cmd = new(GrantSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.AddWithValue("@owner", unchecked((long)ownerId));
        _ = cmd.Parameters.AddWithValue("@guest", unchecked((long)guestId));
        _ = cmd.Parameters.AddWithValue("@updated", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        _ = await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task RevokeAsync(ulong ownerId, ulong guestId, CancellationToken ct = default)
    {
        SqliteConnection conn = await _factory.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        SqliteCommand cmd = new(RevokeSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.AddWithValue("@owner", unchecked((long)ownerId));
        _ = cmd.Parameters.AddWithValue("@guest", unchecked((long)guestId));
        _ = await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }
}
