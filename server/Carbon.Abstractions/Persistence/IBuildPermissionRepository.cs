// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Abstractions.Persistence;

/// <summary>
/// Persists shared building and door access grants (<c>owner_id -&gt; guest_id</c>) so player trust lists
/// survive server restarts (ADR-046 D3).
/// </summary>
public interface IBuildPermissionRepository
{
    /// <summary>Loads all persisted <c>(ownerId, guestId)</c> pairs.</summary>
    Task<IReadOnlyList<(ulong OwnerId, ulong GuestId)>> LoadAllAsync(CancellationToken ct = default);

    /// <summary>Grants <paramref name="guestId"/> permission to modify and pass through <paramref name="ownerId"/>'s structures.</summary>
    Task GrantAsync(ulong ownerId, ulong guestId, CancellationToken ct = default);

    /// <summary>Revokes <paramref name="guestId"/>'s shared permission on <paramref name="ownerId"/>'s structures.</summary>
    Task RevokeAsync(ulong ownerId, ulong guestId, CancellationToken ct = default);
}
