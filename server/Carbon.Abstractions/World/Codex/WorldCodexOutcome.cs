// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Codex;

namespace Carbon.Abstractions.World.Codex;

/// <summary>
/// Authoritative snapshot of a player's Codex state pushed by the server (ADR-079).
/// </summary>
/// <param name="DiscoveredBiomeMask">Bitmask of discovered <c>BiomeKind</c> values.</param>
/// <param name="Kills">Monsters with recorded kills.</param>
/// <param name="DiscoveredItemIds">Discovered item IDs.</param>
/// <param name="Drops">Unlocked Tier-3 drops.</param>
/// <param name="FishRecords">The heaviest landed of each fish.</param>
public readonly record struct WorldCodexOutcome(
    uint DiscoveredBiomeMask,
    CodexKillWire[] Kills,
    ushort[] DiscoveredItemIds,
    CodexDropWire[] Drops,
    CodexFishWire[] FishRecords);
