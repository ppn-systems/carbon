// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Items;
using Carbon.Maps.Biomes;

namespace Carbon.Application.World.Codex;

/// <summary>
/// Encapsulated per-player Codex &amp; Cosmetic Wardrobe domain aggregate backed by pre-allocated fixed arrays
/// so kill, tick, and discovery hot paths perform zero heap allocations (ADR-079).
/// </summary>
internal sealed class PlayerCodexState
{
    /// <summary>Maximum archetype ID covered by the fixed kill table (<c>0..255</c>).</summary>
    public const int MaxArchetypes = 256;

    /// <summary>Maximum item ID covered by the fixed bitset (<c>0..1023</c>).</summary>
    public const int MaxBitsetItems = 1024;

    private readonly uint[] _killsByArchetype = new uint[MaxArchetypes];
    private readonly ulong[] _discoveredItemBits = new ulong[MaxBitsetItems / 64];
    private HashSet<ushort>? _overflowDiscoveredItems;

    /// <summary>Bitmask of discovered <c>BiomeKind</c> values (<c>1u &lt;&lt; (byte)biome</c>).</summary>
    public uint DiscoveredBiomeMask { get; private set; }

    /// <summary>Bitmask of unlocked Codex title IDs (<c>1UL &lt;&lt; titleId</c>).</summary>
    public ulong UnlockedTitleMask { get; private set; }

    /// <summary>Cosmetic override for Head armor (<c>0</c> = default, <c>0xFFFF</c> = hidden, else item ID).</summary>
    public ushort CosmeticHeadId { get; private set; }

    /// <summary>Cosmetic override for Chest armor (<c>0</c> = default, <c>0xFFFF</c> = hidden, else item ID).</summary>
    public ushort CosmeticChestId { get; private set; }

    /// <summary>Cosmetic override for Legs armor (<c>0</c> = default, <c>0xFFFF</c> = hidden, else item ID).</summary>
    public ushort CosmeticLegsId { get; private set; }

    /// <summary>Cosmetic override for Feet armor (<c>0</c> = default, <c>0xFFFF</c> = hidden, else item ID).</summary>
    public ushort CosmeticFeetId { get; private set; }

    /// <summary>Equipped Codex title ID (<c>0</c> = none, <c>1..12</c> = title ID).</summary>
    public ushort EquippedTitleId { get; private set; }

    /// <summary>Cached count of distinct monster archetypes with <c>&gt;= 1</c> kill.</summary>
    public int DistinctMonstersKilled { get; private set; }

    /// <summary>Cached total monster kill count across all archetypes.</summary>
    public ulong TotalMonsterKills { get; private set; }

    /// <summary>Cached total kills across cavern-native monsters.</summary>
    public ulong CavernMonsterKills { get; private set; }

    /// <summary>Cached bitmask of distinct boss archetypes slain at least once.</summary>
    public uint BossesKilledMask { get; private set; }

    /// <summary>Cached count of distinct discovered items.</summary>
    public int DiscoveredItemCount { get; private set; }

    /// <summary>Cached count of distinct discovered consumable/food items.</summary>
    public int DiscoveredConsumableCount { get; private set; }

    /// <summary>Gets or sets whether this aggregate has unpersisted mutations.</summary>
    public bool IsDirty { get; set; }

    /// <summary>Gets or sets whether initial hydration completed.</summary>
    public bool IsHydrated { get; set; }

    internal ReadOnlySpan<uint> KillsByArchetypeSpan => _killsByArchetype;
    internal ReadOnlySpan<ulong> DiscoveredItemBitsSpan => _discoveredItemBits;
    internal IReadOnlyCollection<ushort>? OverflowDiscoveredItems => _overflowDiscoveredItems;

    /// <summary>Returns the recorded kill count for <paramref name="archetypeId"/>.</summary>
    public uint GetKillCount(ushort archetypeId) =>
        archetypeId < MaxArchetypes ? _killsByArchetype[archetypeId] : 0U;

    /// <summary>Returns whether <paramref name="itemId"/> has been discovered.</summary>
    public bool HasDiscoveredItem(uint itemId)
    {
        if (itemId == 0U)
        {
            return false;
        }

        if (itemId < MaxBitsetItems)
        {
            return (_discoveredItemBits[itemId >> 6] & (1UL << (int)(itemId & 63U))) != 0UL;
        }

        return itemId <= ushort.MaxValue && _overflowDiscoveredItems is not null && _overflowDiscoveredItems.Contains((ushort)itemId);
    }

    /// <summary>Returns whether <paramref name="titleId"/> is unlocked.</summary>
    public bool HasUnlockedTitle(ushort titleId) =>
        titleId is >= 1 and <= CodexTitleEvaluator.TitleCount && (this.UnlockedTitleMask & (1UL << titleId)) != 0UL;

    /// <summary>Records a monster kill, updating counters and returning the new kill count (0 B allocation).</summary>
    public uint RecordMonsterKill(ushort archetypeId, bool isCavern, bool isBoss, byte bossBit)
    {
        if (archetypeId == 0 || archetypeId >= MaxArchetypes)
        {
            return 0U;
        }

        uint previous = _killsByArchetype[archetypeId];
        uint next = previous == uint.MaxValue ? uint.MaxValue : previous + 1U;
        _killsByArchetype[archetypeId] = next;
        if (previous == 0U)
        {
            this.DistinctMonstersKilled++;
        }

        this.TotalMonsterKills++;
        if (isCavern)
        {
            this.CavernMonsterKills++;
        }

        if (isBoss)
        {
            this.BossesKilledMask |= 1u << bossBit;
        }

        this.IsDirty = true;
        return next;
    }

    /// <summary>Marks <paramref name="biome"/> discovered; returns <see langword="true"/> only on first discovery (0 B).</summary>
    public bool TryDiscoverBiome(BiomeKind biome)
    {
        byte idx = (byte)biome;
        if (idx >= 32)
        {
            return false;
        }

        uint bit = 1u << idx;
        if ((this.DiscoveredBiomeMask & bit) != 0U)
        {
            return false;
        }

        this.DiscoveredBiomeMask |= bit;
        this.IsDirty = true;
        return true;
    }

    /// <summary>Marks <paramref name="itemId"/> discovered; returns <see langword="true"/> only on first discovery (0 B for &lt; 1024).</summary>
    public bool TryDiscoverItem(uint itemId, bool isConsumable)
    {
        if (itemId == 0U || itemId > ushort.MaxValue)
        {
            return false;
        }

        if (itemId < MaxBitsetItems)
        {
            int word = (int)(itemId >> 6);
            ulong bit = 1UL << (int)(itemId & 63U);
            if ((_discoveredItemBits[word] & bit) != 0UL)
            {
                return false;
            }

            _discoveredItemBits[word] |= bit;
        }
        else
        {
            _overflowDiscoveredItems ??= [];
            if (!_overflowDiscoveredItems.Add((ushort)itemId))
            {
                return false;
            }
        }

        this.DiscoveredItemCount++;
        if (isConsumable)
        {
            this.DiscoveredConsumableCount++;
        }

        this.IsDirty = true;
        return true;
    }

    /// <summary>Re-evaluates all 12 title milestones, returning the lowest newly unlocked title ID (or 0).</summary>
    public ushort EvaluateUnlockedTitles()
    {
        ulong before = this.UnlockedTitleMask;
        ushort newlyUnlocked = CodexTitleEvaluator.Evaluate(this, out ulong updatedMask);
        if (updatedMask != before)
        {
            this.UnlockedTitleMask = updatedMask;
            this.IsDirty = true;
        }

        return newlyUnlocked;
    }

    /// <summary>Updates a cosmetic armor override slot, returning <see langword="true"/> if changed.</summary>
    public bool TrySetCosmeticSlot(byte slotIndex, ushort targetId)
    {
        ushort current = slotIndex switch
        {
            CosmeticSlotIds.HeadSlotIndex => this.CosmeticHeadId,
            CosmeticSlotIds.ChestSlotIndex => this.CosmeticChestId,
            CosmeticSlotIds.LegsSlotIndex => this.CosmeticLegsId,
            CosmeticSlotIds.FeetSlotIndex => this.CosmeticFeetId,
            _ => targetId,
        };
        if (current == targetId)
        {
            return false;
        }

        switch (slotIndex)
        {
            case CosmeticSlotIds.HeadSlotIndex:
                this.CosmeticHeadId = targetId;
                break;
            case CosmeticSlotIds.ChestSlotIndex:
                this.CosmeticChestId = targetId;
                break;
            case CosmeticSlotIds.LegsSlotIndex:
                this.CosmeticLegsId = targetId;
                break;
            case CosmeticSlotIds.FeetSlotIndex:
                this.CosmeticFeetId = targetId;
                break;
            default:
                return false;
        }

        this.IsDirty = true;
        return true;
    }

    /// <summary>Updates the equipped Codex title, returning <see langword="true"/> if changed.</summary>
    public bool TrySetEquippedTitle(ushort titleId)
    {
        if (this.EquippedTitleId == titleId)
        {
            return false;
        }

        this.EquippedTitleId = titleId;
        this.IsDirty = true;
        return true;
    }

    internal void ResetForHydration(
        uint discoveredBiomeMask,
        ulong unlockedTitleMask,
        ushort cosmeticHeadId,
        ushort cosmeticChestId,
        ushort cosmeticLegsId,
        ushort cosmeticFeetId,
        ushort equippedTitleId)
    {
        Array.Clear(_killsByArchetype);
        Array.Clear(_discoveredItemBits);
        _overflowDiscoveredItems?.Clear();
        this.DistinctMonstersKilled = 0;
        this.TotalMonsterKills = 0UL;
        this.CavernMonsterKills = 0UL;
        this.BossesKilledMask = 0U;
        this.DiscoveredItemCount = 0;
        this.DiscoveredConsumableCount = 0;
        this.DiscoveredBiomeMask = discoveredBiomeMask;
        this.UnlockedTitleMask = unlockedTitleMask;
        this.CosmeticHeadId = cosmeticHeadId;
        this.CosmeticChestId = cosmeticChestId;
        this.CosmeticLegsId = cosmeticLegsId;
        this.CosmeticFeetId = cosmeticFeetId;
        this.EquippedTitleId = equippedTitleId;
        this.IsDirty = false;
        this.IsHydrated = true;
    }

    internal void SeedLoadedKill(ushort archetypeId, uint count, bool isCavern, bool isBoss, byte bossBit)
    {
        if (archetypeId == 0 || archetypeId >= MaxArchetypes || count == 0U)
        {
            return;
        }

        if (_killsByArchetype[archetypeId] == 0U)
        {
            this.DistinctMonstersKilled++;
        }

        _killsByArchetype[archetypeId] += count;
        this.TotalMonsterKills += count;
        if (isCavern)
        {
            this.CavernMonsterKills += count;
        }

        if (isBoss)
        {
            this.BossesKilledMask |= 1u << bossBit;
        }
    }

    internal void MergeRuntimeBiomes(uint runtimeBiomeMask) =>
        this.DiscoveredBiomeMask |= runtimeBiomeMask;
}
