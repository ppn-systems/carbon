// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Items;
using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Abstractions.World.Codex;

/// <summary>
/// Immutable client-side snapshot of the local player's Codex, Bestiary kills,
/// discovered biomes/items, unlocked Tier-3 drops, and Cosmetic Wardrobe (ADR-079).
/// </summary>
public sealed class CodexView
{
    private readonly Dictionary<ushort, uint> _killsByArchetype;
    private readonly HashSet<ushort> _discoveredItems;
    private readonly Dictionary<ushort, ushort[]> _unlockedDropsByArchetype;

    /// <summary>Gets the empty default snapshot prior to server sync.</summary>
    public static CodexView Empty { get; } = new(
        0u,
        0UL,
        0,
        0,
        0,
        0,
        0,
        new Dictionary<ushort, uint>(),
        new HashSet<ushort>(),
        new Dictionary<ushort, ushort[]>());

    /// <summary>Initializes a new <see cref="CodexView"/>.</summary>
    public CodexView(
        uint discoveredBiomeMask,
        ulong unlockedTitleMask,
        ushort cosmeticHeadId,
        ushort cosmeticChestId,
        ushort cosmeticLegsId,
        ushort cosmeticFeetId,
        ushort equippedTitleId,
        Dictionary<ushort, uint> killsByArchetype,
        HashSet<ushort> discoveredItems,
        Dictionary<ushort, ushort[]> unlockedDropsByArchetype)
    {
        this.DiscoveredBiomeMask = discoveredBiomeMask;
        this.UnlockedTitleMask = unlockedTitleMask;
        this.CosmeticHeadId = cosmeticHeadId;
        this.CosmeticChestId = cosmeticChestId;
        this.CosmeticLegsId = cosmeticLegsId;
        this.CosmeticFeetId = cosmeticFeetId;
        this.EquippedTitleId = equippedTitleId;
        _killsByArchetype = killsByArchetype;
        _discoveredItems = discoveredItems;
        _unlockedDropsByArchetype = unlockedDropsByArchetype;
    }

    /// <summary>Gets the discovered <see cref="BiomeKind"/> bitmask.</summary>
    public uint DiscoveredBiomeMask { get; }

    /// <summary>Gets the unlocked Codex title bitmask.</summary>
    public ulong UnlockedTitleMask { get; }

    /// <summary>Gets the cosmetic Head armor override (<c>0</c> = default, <c>0xFFFF</c> = hidden, else armor item ID).</summary>
    public ushort CosmeticHeadId { get; }

    /// <summary>Gets the cosmetic Chest armor override.</summary>
    public ushort CosmeticChestId { get; }

    /// <summary>Gets the cosmetic Legs armor override.</summary>
    public ushort CosmeticLegsId { get; }

    /// <summary>Gets the cosmetic Feet armor override.</summary>
    public ushort CosmeticFeetId { get; }

    /// <summary>Gets the equipped Codex title ID (<c>0</c> = none, <c>1..12</c> = title ID).</summary>
    public ushort EquippedTitleId { get; }

    /// <summary>Gets the number of distinct discovered monster species.</summary>
    public int DiscoveredMonsterCount => _killsByArchetype.Count;

    /// <summary>Gets the number of distinct discovered items.</summary>
    public int DiscoveredItemCount => _discoveredItems.Count;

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

    /// <summary>Gets whether <paramref name="titleId"/> is unlocked.</summary>
    public bool IsTitleUnlocked(ushort titleId) =>
        titleId is >= 1 and <= 12 && (this.UnlockedTitleMask & (1UL << titleId)) != 0UL;

    /// <summary>Gets the server-unlocked Tier-3 possible drop item IDs for <paramref name="archetypeId"/>.</summary>
    public ReadOnlySpan<ushort> GetUnlockedDrops(ushort archetypeId) =>
        _unlockedDropsByArchetype.TryGetValue(archetypeId, out ushort[]? drops) ? drops : ReadOnlySpan<ushort>.Empty;

    /// <summary>Gets whether the Head armor slot has a cosmetic override active.</summary>
    public bool IsHeadOverridden => this.CosmeticHeadId != CosmeticSlotIds.None;

    /// <summary>Gets whether the Chest armor slot has a cosmetic override active.</summary>
    public bool IsChestOverridden => this.CosmeticChestId != CosmeticSlotIds.None;

    /// <summary>Gets whether the Legs armor slot has a cosmetic override active.</summary>
    public bool IsLegsOverridden => this.CosmeticLegsId != CosmeticSlotIds.None;

    /// <summary>Gets whether the Feet armor slot has a cosmetic override active.</summary>
    public bool IsFeetOverridden => this.CosmeticFeetId != CosmeticSlotIds.None;

    /// <summary>Resolves the visual Head armor item ID from <paramref name="equippedHeadId"/> and this wardrobe override.</summary>
    public ushort ResolveHeadItemId(ushort equippedHeadId) =>
        CosmeticSlotIds.ResolveVisualItemId(equippedHeadId, this.CosmeticHeadId);

    /// <summary>Resolves the visual Chest armor item ID from <paramref name="equippedChestId"/> and this wardrobe override.</summary>
    public ushort ResolveChestItemId(ushort equippedChestId) =>
        CosmeticSlotIds.ResolveVisualItemId(equippedChestId, this.CosmeticChestId);

    /// <summary>Resolves the visual Legs armor item ID from <paramref name="equippedLegsId"/> and this wardrobe override.</summary>
    public ushort ResolveLegsItemId(ushort equippedLegsId) =>
        CosmeticSlotIds.ResolveVisualItemId(equippedLegsId, this.CosmeticLegsId);

    /// <summary>Resolves the visual Feet armor item ID from <paramref name="equippedFeetId"/> and this wardrobe override.</summary>
    public ushort ResolveFeetItemId(ushort equippedFeetId) =>
        CosmeticSlotIds.ResolveVisualItemId(equippedFeetId, this.CosmeticFeetId);
}
