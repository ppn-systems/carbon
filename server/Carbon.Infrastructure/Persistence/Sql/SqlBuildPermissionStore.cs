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
    private readonly SqlDatabase _database;

    /// <summary>Initializes a new instance of the <see cref="SqlBuildPermissionStore"/> class.</summary>
    /// <param name="database">The database the store runs on.</param>
    public SqlBuildPermissionStore(SqlDatabase database) => _database = database ?? throw new ArgumentNullException(nameof(database));

    /// <inheritdoc/>
    public async Task<IReadOnlyList<(ulong OwnerId, ulong GuestId)>> LoadAllAsync(CancellationToken ct = default)
    {
        DbConnection conn = await _database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbCommand cmd = SqlStatements.Command(conn, null, PersistenceStoreSql.BuildPermissionLoadAllSql);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        return await PersistenceStoreSql.ReadBuildPermissionsAsync(cmd, ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public Task GrantAsync(ulong ownerId, ulong guestId, CancellationToken ct = default) =>
        _database.ExecuteAsync(
            PersistenceStoreSql.BuildPermissionGrantSql,
            ct,
            ("@owner", unchecked((long)ownerId)),
            ("@guest", unchecked((long)guestId)),
            ("@updated", _database.TimeValue(DateTimeOffset.UtcNow)));

    /// <inheritdoc/>
    public Task RevokeAsync(ulong ownerId, ulong guestId, CancellationToken ct = default) =>
        _database.ExecuteAsync(
            PersistenceStoreSql.BuildPermissionRevokeSql, ct, ("@owner", unchecked((long)ownerId)), ("@guest", unchecked((long)guestId)));
}
