// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;

namespace Carbon.Maps.Building;

/// <summary>
/// The chests the world fills: the crypt chest (ADR-126), the miner's cache (ADR-194 D5) and the sea chest (ADR-211). Nothing is put into one, or
/// junk would keep it from filling again.
/// </summary>
public static class WorldChests
{
    /// <summary>Gets whether a structure of this kind is a chest the world fills.</summary>
    public static bool Fills(StructureKind kind) => kind is StructureKind.CryptChest or StructureKind.MinerCache or StructureKind.OldChest or StructureKind.SeaChest;
}
