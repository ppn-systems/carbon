// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Maps.Biomes;

namespace Carbon.Application.World.Players.Activities;

/// <summary>
/// Encapsulated per-player Codex domain aggregate backed by pre-allocated fixed arrays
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
    private readonly Dictionary<ushort, uint> _fishRecords = [];

    /// <summary>Bitmask of discovered <c>BiomeKind</c> values (<c>1u &lt;&lt; (byte)biome</c>).</summary>
    public uint DiscoveredBiomeMask { get; private set; }

    /// <summary>Cached count of distinct discovered items.</summary>
    public int DiscoveredItemCount { get; private set; }

    /// <summary>Gets or sets whether this aggregate has unpersisted mutations.</summary>
    public bool IsDirty { get; set; }

    /// <summary>Gets or sets whether initial hydration completed.</summary>
    public bool IsHydrated { get; set; }

    internal ReadOnlySpan<uint> KillsByArchetypeSpan => _killsByArchetype;
    internal ReadOnlySpan<ulong> DiscoveredItemBitsSpan => _discoveredItemBits;
    internal IReadOnlyCollection<ushort>? OverflowDiscoveredItems => _overflowDiscoveredItems;

    /// <summary>Gets the heaviest landed of each fish, in grams by item id (ADR-209 D5).</summary>
    internal IReadOnlyDictionary<ushort, uint> FishRecords => _fishRecords;

    /// <summary>
    /// Keeps <paramref name="grams"/> when it is the heaviest of the species so far. <paramref name="beaten"/> says that
    /// a lighter one was on record: the first of a species beats nothing.
    /// </summary>
    public bool TryRecordFish(ushort itemId, uint grams, out bool beaten)
    {
        beaten = false;
        if (itemId == 0 || grams == 0U)
        {
            return false;
        }

        bool known = _fishRecords.TryGetValue(itemId, out uint best);
        if (known && grams <= best)
        {
            return false;
        }

        _fishRecords[itemId] = grams;
        beaten = known;
        this.IsDirty = true;
        return true;
    }

    /// <summary>Returns the recorded kill count for <paramref name="archetypeId"/>.</summary>
    internal uint GetKillCount(ushort archetypeId) =>
        archetypeId < MaxArchetypes ? _killsByArchetype[archetypeId] : 0U;

    /// <summary>Returns whether <paramref name="itemId"/> has been discovered.</summary>
    internal bool HasDiscoveredItem(uint itemId)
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

    /// <summary>Gets the discovered item ids: those of the bitset ascending, then the higher ones.</summary>
    internal ushort[] CopyDiscoveredItems()
    {
        if (this.DiscoveredItemCount == 0)
        {
            return [];
        }

        ushort[] items = new ushort[this.DiscoveredItemCount];
        int next = 0;
        for (int w = 0; w < _discoveredItemBits.Length; w++)
        {
            ulong bits = _discoveredItemBits[w];
            while (bits != 0UL)
            {
                items[next++] = (ushort)((w << 6) + BitOperations.TrailingZeroCount(bits));
                bits &= bits - 1UL;
            }
        }

        _overflowDiscoveredItems?.CopyTo(items, next);
        return items;
    }

    /// <summary>Records a monster kill, returning the new kill count (0 B allocation).</summary>
    public uint RecordMonsterKill(ushort archetypeId)
    {
        if (archetypeId == 0 || archetypeId >= MaxArchetypes)
        {
            return 0U;
        }

        uint previous = _killsByArchetype[archetypeId];
        uint next = previous == uint.MaxValue ? uint.MaxValue : previous + 1U;
        _killsByArchetype[archetypeId] = next;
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
    public bool TryDiscoverItem(uint itemId)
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
        this.IsDirty = true;
        return true;
    }

    internal void ResetForHydration(uint discoveredBiomeMask)
    {
        Array.Clear(_killsByArchetype);
        Array.Clear(_discoveredItemBits);
        _overflowDiscoveredItems?.Clear();
        _fishRecords.Clear();
        this.DiscoveredItemCount = 0;
        this.DiscoveredBiomeMask = discoveredBiomeMask;
        this.IsDirty = false;
        this.IsHydrated = true;
    }

    internal void SeedLoadedKill(ushort archetypeId, uint count)
    {
        if (archetypeId == 0 || archetypeId >= MaxArchetypes || count == 0U)
        {
            return;
        }

        _killsByArchetype[archetypeId] += count;
    }

    internal void MergeRuntimeBiomes(uint runtimeBiomeMask) =>
        this.DiscoveredBiomeMask |= runtimeBiomeMask;
}
