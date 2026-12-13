// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Items;

namespace Carbon.Application.World.Codex;

/// <summary>
/// Per-player runtime Codex &amp; Cosmetic Wardrobe state backed by pre-allocated fixed arrays
/// so kill, tick, and discovery hot paths perform zero heap allocations (ADR-079).
/// </summary>
internal sealed class PlayerCodexState
{
    /// <summary>Maximum archetype ID covered by the fixed kill table (<c>0..255</c>).</summary>
    public const int MaxArchetypes = 256;

    /// <summary>Maximum item ID covered by the fixed bitset (<c>0..1023</c>).</summary>
    public const int MaxBitsetItems = 1024;

    /// <summary>Per-archetype monster kill counts.</summary>
    public readonly uint[] KillsByArchetype = new uint[MaxArchetypes];

    /// <summary>Bitset covering discovered item IDs <c>0..1023</c>.</summary>
    public readonly ulong[] DiscoveredItemBits = new ulong[MaxBitsetItems / 64];

    /// <summary>Overflow set allocated only if an item ID <c>&gt;= 1024</c> is ever discovered.</summary>
    public HashSet<ushort>? OverflowDiscoveredItems { get; private set; }

    /// <summary>Bitmask of discovered <c>BiomeKind</c> values (<c>1u &lt;&lt; (byte)biome</c>).</summary>
    public uint DiscoveredBiomeMask { get; set; }

    /// <summary>Bitmask of unlocked Codex title IDs (<c>1UL &lt;&lt; titleId</c>).</summary>
    public ulong UnlockedTitleMask { get; set; }

    /// <summary>Cosmetic override for Head armor (<c>0</c> = default, <c>0xFFFF</c> = hidden, else item ID).</summary>
    public ushort CosmeticHeadId { get; set; }

    /// <summary>Cosmetic override for Chest armor (<c>0</c> = default, <c>0xFFFF</c> = hidden, else item ID).</summary>
    public ushort CosmeticChestId { get; set; }

    /// <summary>Cosmetic override for Legs armor (<c>0</c> = default, <c>0xFFFF</c> = hidden, else item ID).</summary>
    public ushort CosmeticLegsId { get; set; }

    /// <summary>Cosmetic override for Feet armor (<c>0</c> = default, <c>0xFFFF</c> = hidden, else item ID).</summary>
    public ushort CosmeticFeetId { get; set; }

    /// <summary>Equipped Codex title ID (<c>0</c> = none, <c>1..12</c> = title ID).</summary>
    public ushort EquippedTitleId { get; set; }

    /// <summary>Cached count of distinct monster archetypes with <c>&gt;= 1</c> kill.</summary>
    public int DistinctMonstersKilled { get; set; }

    /// <summary>Cached total monster kill count across all archetypes.</summary>
    public ulong TotalMonsterKills { get; set; }

    /// <summary>Cached total kills across cavern-native monsters.</summary>
    public ulong CavernMonsterKills { get; set; }

    /// <summary>Cached bitmask of distinct boss archetypes slain at least once.</summary>
    public uint BossesKilledMask { get; set; }

    /// <summary>Cached count of distinct discovered items.</summary>
    public int DiscoveredItemCount { get; set; }

    /// <summary>Cached count of distinct discovered consumable/food items.</summary>
    public int DiscoveredConsumableCount { get; set; }

    /// <summary>Gets or sets whether this state has unpersisted mutations.</summary>
    public bool IsDirty { get; set; }

    /// <summary>Gets or sets whether initial hydration from <see cref="ICodexStore"/> completed.</summary>
    public bool IsHydrated { get; set; }

    /// <summary>Returns whether <paramref name="itemId"/> has been discovered.</summary>
    public bool HasDiscoveredItem(uint itemId)
    {
        if (itemId == 0U)
        {
            return false;
        }

        if (itemId < MaxBitsetItems)
        {
            return (this.DiscoveredItemBits[itemId >> 6] & (1UL << (int)(itemId & 63U))) != 0UL;
        }

        return itemId <= ushort.MaxValue && this.OverflowDiscoveredItems is not null && this.OverflowDiscoveredItems.Contains((ushort)itemId);
    }

    /// <summary>Marks <paramref name="itemId"/> discovered, returning <see langword="true"/> only on first discovery.</summary>
    public bool TryMarkItemDiscovered(uint itemId, bool isConsumable)
    {
        if (itemId == 0U || itemId > ushort.MaxValue)
        {
            return false;
        }

        if (itemId < MaxBitsetItems)
        {
            int word = (int)(itemId >> 6);
            ulong bit = 1UL << (int)(itemId & 63U);
            if ((this.DiscoveredItemBits[word] & bit) != 0UL)
            {
                return false;
            }

            this.DiscoveredItemBits[word] |= bit;
        }
        else
        {
            this.OverflowDiscoveredItems ??= [];
            if (!this.OverflowDiscoveredItems.Add((ushort)itemId))
            {
                return false;
            }
        }

        this.DiscoveredItemCount++;
        if (isConsumable)
        {
            this.DiscoveredConsumableCount++;
        }

        return true;
    }

    /// <summary>Returns whether <paramref name="titleId"/> is unlocked.</summary>
    public bool HasUnlockedTitle(ushort titleId) =>
        titleId is >= 1 and <= CodexTitleEvaluator.TitleCount && (this.UnlockedTitleMask & (1UL << titleId)) != 0UL;

    /// <summary>Gets the cosmetic override ID for <paramref name="slotIndex"/> (<c>0..3</c>).</summary>
    public ushort GetCosmeticSlot(byte slotIndex) =>
        slotIndex switch
        {
            CosmeticSlotIds.HeadSlotIndex => this.CosmeticHeadId,
            CosmeticSlotIds.ChestSlotIndex => this.CosmeticChestId,
            CosmeticSlotIds.LegsSlotIndex => this.CosmeticLegsId,
            CosmeticSlotIds.FeetSlotIndex => this.CosmeticFeetId,
            _ => CosmeticSlotIds.None,
        };

    /// <summary>Sets the cosmetic override ID for <paramref name="slotIndex"/> (<c>0..3</c>).</summary>
    public void SetCosmeticSlot(byte slotIndex, ushort targetId)
    {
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
                break;
        }
    }

    /// <summary>Serializes the current state into a <see cref="CharacterCodexRecord"/> for persistence.</summary>
    public CharacterCodexRecord ToRecord(Guid characterId, DateTimeOffset updatedAtUtc)
    {
        int nonZeroKills = 0;
        for (int i = 0; i < this.KillsByArchetype.Length; i++)
        {
            if (this.KillsByArchetype[i] > 0U)
            {
                nonZeroKills++;
            }
        }

        byte[] killsBlob = nonZeroKills == 0 ? [] : new byte[nonZeroKills * 6];
        int kOff = 0;
        for (int i = 0; i < this.KillsByArchetype.Length; i++)
        {
            uint count = this.KillsByArchetype[i];
            if (count == 0U)
            {
                continue;
            }

            BinaryPrimitives.WriteUInt16LittleEndian(killsBlob.AsSpan(kOff, 2), (ushort)i);
            BinaryPrimitives.WriteUInt32LittleEndian(killsBlob.AsSpan(kOff + 2, 4), count);
            kOff += 6;
        }

        List<ushort> itemIds = [];
        for (int w = 0; w < this.DiscoveredItemBits.Length; w++)
        {
            ulong bits = this.DiscoveredItemBits[w];
            while (bits != 0UL)
            {
                int bit = System.Numerics.BitOperations.TrailingZeroCount(bits);
                itemIds.Add((ushort)((w << 6) + bit));
                bits &= bits - 1UL;
            }
        }

        if (this.OverflowDiscoveredItems is not null)
        {
            foreach (ushort id in this.OverflowDiscoveredItems)
            {
                itemIds.Add(id);
            }
        }

        byte[] itemsBlob = itemIds.Count == 0 ? [] : new byte[itemIds.Count * 2];
        for (int i = 0; i < itemIds.Count; i++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(itemsBlob.AsSpan(i * 2, 2), itemIds[i]);
        }

        return new CharacterCodexRecord(
            characterId,
            killsBlob,
            this.DiscoveredBiomeMask,
            itemsBlob,
            this.UnlockedTitleMask,
            this.CosmeticHeadId,
            this.CosmeticChestId,
            this.CosmeticLegsId,
            this.CosmeticFeetId,
            this.EquippedTitleId,
            updatedAtUtc);
    }

    /// <summary>Applies a loaded <see cref="CharacterCodexRecord"/> into this pre-allocated state.</summary>
    public void ApplyRecord(
        CharacterCodexRecord record,
        bool[] isBossByArchetype,
        bool[] isCavernByArchetype,
        byte[] bossBitByArchetype,
        bool[] isConsumableByItem)
    {
        Array.Clear(this.KillsByArchetype);
        Array.Clear(this.DiscoveredItemBits);
        this.OverflowDiscoveredItems?.Clear();
        this.DistinctMonstersKilled = 0;
        this.TotalMonsterKills = 0UL;
        this.CavernMonsterKills = 0UL;
        this.BossesKilledMask = 0U;
        this.DiscoveredItemCount = 0;
        this.DiscoveredConsumableCount = 0;

        ReadOnlySpan<byte> kills = record.KillsBlob;
        for (int off = 0; off + 6 <= kills.Length; off += 6)
        {
            ushort archetypeId = BinaryPrimitives.ReadUInt16LittleEndian(kills.Slice(off, 2));
            uint count = BinaryPrimitives.ReadUInt32LittleEndian(kills.Slice(off + 2, 4));
            if (archetypeId >= MaxArchetypes || count == 0U)
            {
                continue;
            }

            if (this.KillsByArchetype[archetypeId] == 0U)
            {
                this.DistinctMonstersKilled++;
            }

            this.KillsByArchetype[archetypeId] += count;
            this.TotalMonsterKills += count;
            if (isCavernByArchetype[archetypeId])
            {
                this.CavernMonsterKills += count;
            }

            if (isBossByArchetype[archetypeId])
            {
                this.BossesKilledMask |= 1u << bossBitByArchetype[archetypeId];
            }
        }

        ReadOnlySpan<byte> items = record.DiscoveredItemsBlob;
        for (int off = 0; off + 2 <= items.Length; off += 2)
        {
            ushort itemId = BinaryPrimitives.ReadUInt16LittleEndian(items.Slice(off, 2));
            bool isConsumable = itemId < isConsumableByItem.Length && isConsumableByItem[itemId];
            _ = this.TryMarkItemDiscovered(itemId, isConsumable);
        }

        this.DiscoveredBiomeMask = record.DiscoveredBiomeMask;
        this.UnlockedTitleMask = record.UnlockedTitleMask;
        this.CosmeticHeadId = record.CosmeticHeadId;
        this.CosmeticChestId = record.CosmeticChestId;
        this.CosmeticLegsId = record.CosmeticLegsId;
        this.CosmeticFeetId = record.CosmeticFeetId;
        this.EquippedTitleId = record.EquippedTitleId;
        this.IsDirty = false;
        this.IsHydrated = true;
    }
}
