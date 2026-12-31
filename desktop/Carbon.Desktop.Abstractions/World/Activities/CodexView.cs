// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Abstractions.World.Activities;

/// <summary>
/// Immutable client-side snapshot of the local player's Codex, Bestiary kills,
/// discovered biomes/items, and unlocked Tier-3 drops (ADR-079).
/// </summary>
public sealed class CodexView
{
    private readonly Dictionary<ushort, uint> _killsByArchetype;
    private readonly HashSet<ushort> _discoveredItems;
    private readonly Dictionary<ushort, ushort[]> _unlockedDropsByArchetype;
    private readonly Dictionary<ushort, uint>? _fishRecords;

    /// <summary>Gets the empty default snapshot prior to server sync.</summary>
    public static CodexView Empty { get; } = new(
        0u,
        new Dictionary<ushort, uint>(),
        new HashSet<ushort>(),
        new Dictionary<ushort, ushort[]>());

    /// <summary>Initializes a new <see cref="CodexView"/>.</summary>
    public CodexView(
        uint discoveredBiomeMask,
        Dictionary<ushort, uint> killsByArchetype,
        HashSet<ushort> discoveredItems,
        Dictionary<ushort, ushort[]> unlockedDropsByArchetype,
        Dictionary<ushort, uint>? fishRecords = null)
    {
        _fishRecords = fishRecords;
        this.DiscoveredBiomeMask = discoveredBiomeMask;
        _killsByArchetype = killsByArchetype;
        _discoveredItems = discoveredItems;
        _unlockedDropsByArchetype = unlockedDropsByArchetype;
    }

    /// <summary>Gets the discovered <see cref="BiomeKind"/> bitmask.</summary>
    public uint DiscoveredBiomeMask { get; }

    /// <summary>Gets the number of distinct discovered monster species.</summary>
    public int DiscoveredMonsterCount => _killsByArchetype.Count;

    /// <summary>Gets the recorded kill count for <paramref name="archetypeId"/>.</summary>
    public uint GetKillCount(ushort archetypeId) =>
        _killsByArchetype.TryGetValue(archetypeId, out uint kills) ? kills : 0U;

    /// <summary>Gets whether <paramref name="biome"/> has been explored.</summary>
    public bool IsBiomeDiscovered(BiomeKind biome)
    {
        byte idx = (byte)biome;
        return idx < 32 && (this.DiscoveredBiomeMask & (1u << idx)) != 0U;
    }

    /// <summary>Gets whether <paramref name="itemId"/> has been discovered.</summary>
    public bool IsItemDiscovered(ushort itemId) => _discoveredItems.Contains(itemId);

    /// <summary>Gets the heaviest landed of this fish in grams, or <c>0</c> for none.</summary>
    public uint GetFishRecord(ushort itemId) =>
        _fishRecords is not null && _fishRecords.TryGetValue(itemId, out uint grams) ? grams : 0U;

    /// <summary>Gets the server-unlocked Tier-3 possible drop item IDs for <paramref name="archetypeId"/>.</summary>
    public ReadOnlySpan<ushort> GetUnlockedDrops(ushort archetypeId) =>
        _unlockedDropsByArchetype.TryGetValue(archetypeId, out ushort[]? drops) ? drops : ReadOnlySpan<ushort>.Empty;
}
