// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;

namespace Carbon.Infrastructure.Persistence.Sql;

/// <summary>Shared building and door access grants in SQL (table <c>build_permissions</c>, ADR-046 D3).</summary>
public sealed class SqlBuildPermissionStore : IBuildPermissionStore
{
    private const string LoadAllSql = "SELECT owner_id, guest_id FROM build_permissions;";

    private const string GrantSql = """
        INSERT INTO build_permissions (owner_id, guest_id, updated_at_ms)
        VALUES (@owner, @guest, @updated)
        ON CONFLICT (owner_id, guest_id) DO UPDATE
        SET updated_at_ms = excluded.updated_at_ms;
        """;

    private const string RevokeSql = "DELETE FROM build_permissions WHERE owner_id = @owner AND guest_id = @guest;";

    private readonly SqlDatabase _database;

    /// <summary>Initializes a new instance of the <see cref="SqlBuildPermissionStore"/> class.</summary>
    /// <param name="database">The database the store runs on.</param>
    public SqlBuildPermissionStore(SqlDatabase database) => _database = database ?? throw new ArgumentNullException(nameof(database));

    /// <inheritdoc/>
    public async Task<IReadOnlyList<(ulong OwnerId, ulong GuestId)>> LoadAllAsync(CancellationToken ct = default)
    {
        DbConnection conn = await _database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbCommand cmd = SqlStatements.Command(conn, null, LoadAllSql);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        DbDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);

        List<(ulong OwnerId, ulong GuestId)> results = [];
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            results.Add((unchecked((ulong)reader.GetInt64(0)), unchecked((ulong)reader.GetInt64(1))));
        }

        return results;
    }

    /// <inheritdoc/>
    public Task GrantAsync(ulong ownerId, ulong guestId, CancellationToken ct = default) =>
        _database.ExecuteAsync(
            GrantSql,
            ct,
            ("@owner", unchecked((long)ownerId)),
            ("@guest", unchecked((long)guestId)),
            ("@updated", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));

    /// <inheritdoc/>
    public Task RevokeAsync(ulong ownerId, ulong guestId, CancellationToken ct = default) =>
        _database.ExecuteAsync(
            RevokeSql, ct, ("@owner", unchecked((long)ownerId)), ("@guest", unchecked((long)guestId)));
}
