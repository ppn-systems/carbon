// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Npgsql;

namespace Carbon.Infrastructure.Persistence.Postgres;

/// <summary>PostgreSQL store of shared building and door access grants (<c>build_permissions</c>, ADR-046 D3).</summary>
public sealed class PostgresBuildPermissionStore : IBuildPermissionStore
{
    private const string GrantSql = """
        INSERT INTO build_permissions (owner_id, guest_id, updated_at_utc)
        VALUES (@owner, @guest, @updated)
        ON CONFLICT (owner_id, guest_id) DO UPDATE
        SET updated_at_utc = EXCLUDED.updated_at_utc;
        """;

    private readonly NpgsqlDataSource _dataSource;

    /// <summary>Initializes a new instance of the <see cref="PostgresBuildPermissionStore"/> class.</summary>
    public PostgresBuildPermissionStore(NpgsqlDataSource dataSource) =>
        _dataSource = dataSource ?? throw new ArgumentNullException(nameof(dataSource));

    /// <inheritdoc/>
    public async Task<IReadOnlyList<(ulong OwnerId, ulong GuestId)>> LoadAllAsync(CancellationToken ct = default)
    {
        NpgsqlConnection conn = await _dataSource.OpenConnectionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        NpgsqlCommand cmd = new(PersistenceStoreSql.BuildPermissionLoadAllSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        return await PersistenceStoreSql.ReadBuildPermissionsAsync(cmd, ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task GrantAsync(ulong ownerId, ulong guestId, CancellationToken ct = default)
    {
        NpgsqlConnection conn = await _dataSource.OpenConnectionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        NpgsqlCommand cmd = new(GrantSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.AddWithValue("owner", unchecked((long)ownerId));
        _ = cmd.Parameters.AddWithValue("guest", unchecked((long)guestId));
        _ = cmd.Parameters.AddWithValue("updated", DateTimeOffset.UtcNow);
        _ = await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task RevokeAsync(ulong ownerId, ulong guestId, CancellationToken ct = default)
    {
        NpgsqlConnection conn = await _dataSource.OpenConnectionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        NpgsqlCommand cmd = new(PersistenceStoreSql.BuildPermissionRevokeSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.AddWithValue("owner", unchecked((long)ownerId));
        _ = cmd.Parameters.AddWithValue("guest", unchecked((long)guestId));
        _ = await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }
}
