// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Application.Data.Tables.World;
using Nalix.Database;

namespace Carbon.Application.Data.Stores.World;

/// <summary>Shared building and door access grants over <c>Nalix.Database</c> (table <c>build_permissions</c>, ADR-046 D3).</summary>
public sealed class BuildPermissionStore
{
    private readonly CarbonDatabase _database;

    internal BuildPermissionStore(CarbonDatabase database) => _database = database;

    /// <summary>Loads all owner-to-guest build permission grants.</summary>
    public Task<IReadOnlyList<(ulong OwnerId, ulong GuestId)>> LoadAllAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<(ulong OwnerId, ulong GuestId)>>(_database.Read(static snap =>
        {
            List<(ulong, ulong)> rows = [];
            foreach (BuildPermission row in snap.Scan<ulong, BuildPermission>())
            {
                rows.Add((row.OwnerId, row.GuestId));
            }

            return rows;
        }));
    }

    /// <summary>Grants build permission from <paramref name="ownerId"/> to <paramref name="guestId"/>.</summary>
    public Task GrantAsync(ulong ownerId, ulong guestId, CancellationToken ct = default) =>
        _database.WriteAsync("build_permissions", "INSERT", (ownerId, guestId), static (tx, pair) =>
        {
            TableSet<ulong, BuildPermission> table = tx.Table<ulong, BuildPermission>();
            if (!table.TryFindByUniqueIndex(BuildPermission.IndexByOwnerIdAndGuestId, (pair.ownerId, pair.guestId), out _))
            {
                _ = table.Insert(new BuildPermission { OwnerId = pair.ownerId, GuestId = pair.guestId });
            }
        }, ct);

    /// <summary>Revokes build permission from <paramref name="ownerId"/> to <paramref name="guestId"/>.</summary>
    public Task RevokeAsync(ulong ownerId, ulong guestId, CancellationToken ct = default) =>
        _database.WriteAsync("build_permissions", "DELETE", (ownerId, guestId), static (tx, pair) =>
        {
            TableSet<ulong, BuildPermission> table = tx.Table<ulong, BuildPermission>();
            if (table.TryFindByUniqueIndex(BuildPermission.IndexByOwnerIdAndGuestId, (pair.ownerId, pair.guestId), out BuildPermission row))
            {
                _ = table.Delete(row.Id);
            }
        }, ct);
}
