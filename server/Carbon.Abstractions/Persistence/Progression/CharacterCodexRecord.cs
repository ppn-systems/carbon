// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Abstractions.Persistence.Progression;

/// <summary>
/// Persisted per-character Codex, Bestiary kills, and discovered biomes/items state (ADR-079).
/// </summary>
/// <param name="CharacterId">Character identifier.</param>
/// <param name="KillsBlob">Compact little-endian pairs of <c>(ushort archetypeId, uint killCount)</c>.</param>
/// <param name="DiscoveredBiomeMask">Bitmask of discovered <c>BiomeKind</c> values (<c>1u &lt;&lt; (byte)biome</c>).</param>
/// <param name="DiscoveredItemsBlob">Compact little-endian <c>ushort</c> array of discovered item IDs.</param>
/// <param name="FishRecordsBlob">Compact little-endian pairs of <c>(ushort itemId, uint grams)</c>: the heaviest of each fish landed.</param>
public sealed record CharacterCodexRecord(
    Guid CharacterId,
    byte[] KillsBlob,
    uint DiscoveredBiomeMask,
    byte[] DiscoveredItemsBlob,
    byte[] FishRecordsBlob);
