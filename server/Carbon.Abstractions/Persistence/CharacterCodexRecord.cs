// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Abstractions.Persistence;

/// <summary>
/// Persisted per-character Codex, Bestiary kills, discovered biomes/items, and Cosmetic Wardrobe state (ADR-079).
/// </summary>
/// <param name="CharacterId">Character identifier.</param>
/// <param name="KillsBlob">Compact little-endian pairs of <c>(ushort archetypeId, uint killCount)</c>.</param>
/// <param name="DiscoveredBiomeMask">Bitmask of discovered <c>BiomeKind</c> values (<c>1u &lt;&lt; (byte)biome</c>).</param>
/// <param name="DiscoveredItemsBlob">Compact little-endian <c>ushort</c> array of discovered item IDs.</param>
/// <param name="UnlockedTitleMask">Bitmask of unlocked Codex title IDs (<c>1UL &lt;&lt; titleId</c>).</param>
/// <param name="CosmeticHeadId">Cosmetic Head override (<c>0</c> = default, <c>0xFFFF</c> = hidden, else armor item ID).</param>
/// <param name="CosmeticChestId">Cosmetic Chest override (<c>0</c> = default, <c>0xFFFF</c> = hidden, else armor item ID).</param>
/// <param name="CosmeticLegsId">Cosmetic Legs override (<c>0</c> = default, <c>0xFFFF</c> = hidden, else armor item ID).</param>
/// <param name="CosmeticFeetId">Cosmetic Feet override (<c>0</c> = default, <c>0xFFFF</c> = hidden, else armor item ID).</param>
/// <param name="EquippedTitleId">Equipped Codex title ID (<c>0</c> = none, <c>1..12</c> = title ID).</param>
/// <param name="UpdatedAtUtc">Last update timestamp in UTC.</param>
public sealed record CharacterCodexRecord(
    Guid CharacterId,
    byte[] KillsBlob,
    uint DiscoveredBiomeMask,
    byte[] DiscoveredItemsBlob,
    ulong UnlockedTitleMask,
    ushort CosmeticHeadId,
    ushort CosmeticChestId,
    ushort CosmeticLegsId,
    ushort CosmeticFeetId,
    ushort EquippedTitleId,
    DateTimeOffset UpdatedAtUtc);
