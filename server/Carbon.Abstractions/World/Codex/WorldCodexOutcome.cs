// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;

namespace Carbon.Abstractions.World.Codex;

/// <summary>
/// Authoritative snapshot of a player's Codex &amp; Cosmetic Wardrobe state returned by <see cref="IWorldCodexService"/> (ADR-079).
/// </summary>
/// <param name="Status">Operation status code.</param>
/// <param name="DiscoveredBiomeMask">Bitmask of discovered <c>BiomeKind</c> values.</param>
/// <param name="UnlockedTitleMask">Bitmask of unlocked Codex title IDs (<c>1UL &lt;&lt; titleId</c>).</param>
/// <param name="CosmeticHeadId">Cosmetic Head override (<c>0</c> = default, <c>0xFFFF</c> = hidden, else armor item ID).</param>
/// <param name="CosmeticChestId">Cosmetic Chest override (<c>0</c> = default, <c>0xFFFF</c> = hidden, else armor item ID).</param>
/// <param name="CosmeticLegsId">Cosmetic Legs override (<c>0</c> = default, <c>0xFFFF</c> = hidden, else armor item ID).</param>
/// <param name="CosmeticFeetId">Cosmetic Feet override (<c>0</c> = default, <c>0xFFFF</c> = hidden, else armor item ID).</param>
/// <param name="EquippedTitleId">Equipped Codex title ID (<c>0</c> = none, <c>1..12</c> = title ID).</param>
/// <param name="MonsterArchetypeIds">Monster archetype IDs with recorded kills.</param>
/// <param name="MonsterKillCounts">Kill counts parallel to <paramref name="MonsterArchetypeIds"/>.</param>
/// <param name="DiscoveredItemIds">Discovered item IDs.</param>
/// <param name="DropOwnerArchetypeIds">Owner monster archetype IDs for unlocked Tier-3 drops.</param>
/// <param name="DropItemIds">Possible drop item IDs parallel to <paramref name="DropOwnerArchetypeIds"/>.</param>
public readonly record struct WorldCodexOutcome(
    OpStatus Status,
    uint DiscoveredBiomeMask,
    ulong UnlockedTitleMask,
    ushort CosmeticHeadId,
    ushort CosmeticChestId,
    ushort CosmeticLegsId,
    ushort CosmeticFeetId,
    ushort EquippedTitleId,
    ushort[] MonsterArchetypeIds,
    uint[] MonsterKillCounts,
    ushort[] DiscoveredItemIds,
    ushort[] DropOwnerArchetypeIds,
    ushort[] DropItemIds)
{
    /// <summary>Gets an empty failed outcome for <paramref name="status"/>.</summary>
    public static WorldCodexOutcome Failed(OpStatus status) =>
        new(status, 0u, 0UL, 0, 0, 0, 0, 0, [], [], [], [], []);
}
