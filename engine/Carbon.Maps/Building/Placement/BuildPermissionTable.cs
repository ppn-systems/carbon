// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Concurrent;
using Carbon.Maps.Building.Structures;

namespace Carbon.Maps.Building.Placement;

/// <summary>
/// Default permission policy: unowned structures are public, faction-owned structures (<see cref="StructureOwners"/>) are
/// closed to everyone but the faction itself, otherwise only the owner and players the owner granted. One table serves every
/// world of a server, so it is thread-safe, and asking it allocates nothing.
/// </summary>
public sealed class BuildPermissionTable : IBuildPermissions
{
    private readonly ConcurrentDictionary<(ulong OwnerId, ulong GuestId), bool> _grants = new();

    /// <summary>Allows <paramref name="guestId"/> to modify everything owned by <paramref name="ownerId"/>.</summary>
    /// <param name="ownerId">Owner player id.</param>
    /// <param name="guestId">Guest player id.</param>
    public void Grant(ulong ownerId, ulong guestId) => _grants[(ownerId, guestId)] = true;

    /// <summary>Revokes a previous <see cref="Grant"/>.</summary>
    /// <param name="ownerId">Owner player id.</param>
    /// <param name="guestId">Guest player id.</param>
    /// <returns><c>true</c> when a grant was removed.</returns>
    public bool Revoke(ulong ownerId, ulong guestId) => _grants.TryRemove((ownerId, guestId), out _);

    /// <inheritdoc/>
    public bool CanModify(ulong actorId, ulong ownerId) =>
        StructureOwners.IsFaction(ownerId) ? actorId == ownerId :
        ownerId == 0 || actorId == ownerId || _grants.ContainsKey((ownerId, actorId));
}
