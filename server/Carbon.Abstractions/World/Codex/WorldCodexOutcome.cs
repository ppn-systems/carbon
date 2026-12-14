// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.World.Codex;

/// <summary>
/// Authoritative snapshot of a player's Codex state pushed by the server (ADR-079).
/// </summary>
/// <param name="DiscoveredBiomeMask">Bitmask of discovered <c>BiomeKind</c> values.</param>
/// <param name="MonsterArchetypeIds">Monster archetype IDs with recorded kills.</param>
/// <param name="MonsterKillCounts">Kill counts parallel to <paramref name="MonsterArchetypeIds"/>.</param>
/// <param name="DiscoveredItemIds">Discovered item IDs.</param>
/// <param name="DropOwnerArchetypeIds">Owner monster archetype IDs for unlocked Tier-3 drops.</param>
/// <param name="DropItemIds">Possible drop item IDs parallel to <paramref name="DropOwnerArchetypeIds"/>.</param>
public readonly record struct WorldCodexOutcome(
    uint DiscoveredBiomeMask,
    ushort[] MonsterArchetypeIds,
    uint[] MonsterKillCounts,
    ushort[] DiscoveredItemIds,
    ushort[] DropOwnerArchetypeIds,
    ushort[] DropItemIds);
