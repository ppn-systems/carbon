// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Common;

namespace Carbon.Application.World.FastTravel;

/// <summary>
/// Read-only world endpoint queried by <see cref="WaystoneTravelService"/> for owned beds and waystones.
/// </summary>
public interface IWaystoneWorldEndpoint
{
    /// <summary>Gets the unique world identifier.</summary>
    string Id { get; }

    /// <summary>Gets the world kind.</summary>
    WorldKind Kind { get; }

    /// <summary>Attempts to find an intact bed owned by <paramref name="ownerId"/> in this world.</summary>
    bool TryFindOwnedBed(ulong ownerId, out int tileX, out int tileY);

    /// <summary>Appends all intact waystone tile coordinates owned by <paramref name="ownerId"/> in this world.</summary>
    void CollectWaystones(ulong ownerId, List<(int TileX, int TileY)> results);
}
