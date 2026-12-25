// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Application.World.FastTravel;

/// <summary>
/// Read-only world endpoint queried by <see cref="WaystoneTravelService"/> for owned beds and waystones.
/// </summary>
public interface IWaystoneWorldEndpoint
{
    /// <summary>Gets the unique world identifier.</summary>
    string Id { get; }

    /// <summary>Gets whether the bed on the tile may still be the home of <paramref name="ownerId"/> (ADR-139).</summary>
    bool IsHomeBed(ulong ownerId, int tileX, int tileY);

    /// <summary>
    /// Attempts to find the intact bed owned by <paramref name="ownerId"/> with the lowest row and column in this world.
    /// </summary>
    bool TryFindOwnedBed(ulong ownerId, out int tileX, out int tileY);

    /// <summary>Appends all intact waystone tile coordinates owned by <paramref name="ownerId"/> in this world.</summary>
    void CollectWaystones(ulong ownerId, List<(int TileX, int TileY)> results);

    /// <summary>Gets the player-given name of the structure on the tile, or an empty string.</summary>
    string WaystoneNameAt(int tileX, int tileY);

    /// <summary>Gets the generated biome of the tile, as its <see cref="Carbon.Maps.Biomes.BiomeKind"/> number.</summary>
    byte BiomeAt(int tileX, int tileY);
}
