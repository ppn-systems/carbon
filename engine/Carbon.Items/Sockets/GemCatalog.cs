// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using Carbon.Contracts.Items.Inventory;
using Carbon.Data.Registry;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Items.Sockets;

/// <summary>
/// The validated gem rules compiled from <c>gems.json</c> (ADR-093, ADR-198): which items have sockets, which item each
/// gem is, what it gives in a weapon or in armor, and what the forge charges. Compiled once per config load; reading it
/// allocates nothing.
/// </summary>
public sealed class GemCatalog
{
    private readonly FrozenDictionary<uint, (byte Count, bool IsWeapon)> _socketsByItem;
    private readonly ImmutableArray<(GemStat Stat, float Value)> _effects;
    private readonly ImmutableArray<uint> _itemByCode;
    private readonly FrozenDictionary<uint, byte> _codeByItem;
    private readonly ImmutableArray<long> _combineGold;
    private readonly long _insertGoldPerTier;
    private readonly int _removeCostMultiplier;

    internal GemCatalog(
        Dictionary<uint, (byte Count, bool IsWeapon)> socketsByItem,
        GemTable gems,
        long insertGoldPerTier,
        int removeCostMultiplier,
        GemCraft craft,
        DrillRules drill)
    {
        _socketsByItem = socketsByItem.ToFrozenDictionary();
        _effects = gems.Effects;
        _itemByCode = gems.ItemByCode;
        _codeByItem = gems.CodeByItem.ToFrozenDictionary();
        _insertGoldPerTier = insertGoldPerTier;
        _removeCostMultiplier = removeCostMultiplier;
        this.RoughGemItemId = craft.RoughGemItemId;
        this.CutCount = craft.CutCount;
        this.CombineCount = craft.CombineCount;
        _combineGold = craft.CombineGold;
        this.Drill = drill;
    }

    /// <summary>Gets the item a gem is cut from (0 when there are no gems).</summary>
    public uint RoughGemItemId { get; }

    /// <summary>Gets how many gems one cut gives, each rolled for itself.</summary>
    public int CutCount { get; }

    /// <summary>Gets how many equal gems combine into one of the next level.</summary>
    public int CombineCount { get; }

    /// <summary>Gets the gold of one combination that makes a gem of <paramref name="level"/> (ADR-226).</summary>
    /// <param name="level">Level made, from 2.</param>
    /// <returns>Gold.</returns>
    public long GetCombineGold(int level) => _combineGold[Math.Clamp(level - 2, 0, _combineGold.Length - 1)];

    /// <summary>Gets what drilling a socket costs and how likely it is (ADR-197).</summary>
    public DrillRules Drill { get; }

    /// <summary>Gets the item of a loose <paramref name="gem"/>; 0 for no gem.</summary>
    /// <param name="gem">Gem.</param>
    /// <returns>Item id.</returns>
    public uint ItemOf(Gem gem) => gem.IsValid ? _itemByCode[gem.Code - 1] : 0U;

    /// <summary>Gets the gem a loose item is, or <c>default</c> when <paramref name="itemId"/> is no gem.</summary>
    /// <param name="itemId">Item id.</param>
    /// <returns>The gem.</returns>
    public Gem GemOf(uint itemId) => _codeByItem.TryGetValue(itemId, out byte code) ? new Gem(code) : default;

    /// <summary>Gets how many sockets <paramref name="itemId"/> can have; they are there once drilled (ADR-197 D5).</summary>
    /// <param name="itemId">Item id.</param>
    /// <returns><c>0</c> to <see cref="ItemSockets.Capacity"/>.</returns>
    public int GetSocketCount(uint itemId) => _socketsByItem.TryGetValue(itemId, out (byte Count, bool IsWeapon) sockets) ? sockets.Count : 0;

    /// <summary>Gets the gold to set a gem into an item of <paramref name="tier"/>.</summary>
    /// <param name="tier">Item tier.</param>
    /// <returns>Gold.</returns>
    public long GetInsertGold(int tier) => _insertGoldPerTier * Math.Max(1, tier);

    /// <summary>Gets the gold to take a gem out of an item of <paramref name="tier"/>.</summary>
    /// <param name="tier">Item tier.</param>
    /// <returns>Gold.</returns>
    public long GetRemoveGold(int tier) => this.GetInsertGold(tier) * _removeCostMultiplier;

    /// <summary>Gets what <paramref name="gem"/> gives in a weapon or in armor.</summary>
    /// <param name="gem">Gem.</param>
    /// <param name="inWeapon">Whether it sits in a weapon.</param>
    /// <returns>The stat and percent; <see cref="GemStat.None"/> for no gem.</returns>
    public (GemStat Stat, float Value) GetEffect(Gem gem, bool inWeapon)
    {
        int index = ((gem.Code - 1) * 2) + (inWeapon ? 0 : 1);
        return gem.IsValid && index < _effects.Length ? _effects[index] : (GemStat.None, 0f);
    }

    /// <summary>Gets the armor percent the gems of <paramref name="piece"/> add to that piece's own defense.</summary>
    /// <param name="piece">An armor piece.</param>
    /// <returns>Percent.</returns>
    public float GetArmorPercent(in ItemSlot piece)
    {
        if (piece.Sockets.IsEmpty)
        {
            return 0f;
        }

        float percent = 0f;
        int count = this.GetSocketCount(piece.ItemId);
        for (int i = 0; i < count; i++)
        {
            (GemStat stat, float value) = this.GetEffect(piece.Sockets[i], inWeapon: false);
            percent += stat == GemStat.ArmorPercent ? value : 0f;
        }

        return percent;
    }

    /// <summary>Gets the share of wear the gems of a weapon take away, in percent; 0 for anything else.</summary>
    /// <param name="slot">The wearing item.</param>
    /// <returns>Percent.</returns>
    public float GetWearPercent(in ItemSlot slot)
    {
        if (slot.Sockets.IsEmpty || !_socketsByItem.TryGetValue(slot.ItemId, out (byte Count, bool IsWeapon) sockets) || !sockets.IsWeapon)
        {
            return 0f;
        }

        float percent = 0f;
        for (int i = 0; i < sockets.Count; i++)
        {
            (GemStat stat, float value) = this.GetEffect(slot.Sockets[i], inWeapon: true);
            percent += stat == GemStat.DurabilityLossPercent ? value : 0f;
        }

        return percent;
    }

    /// <summary>
    /// Sums the gems of the worn armor and of the held item when it is a weapon. <see cref="GemStat.ArmorPercent"/> is per
    /// piece and is read with <see cref="GetArmorPercent"/>.
    /// </summary>
    /// <param name="items">Item definitions, which say whether the held item is a weapon.</param>
    /// <param name="inventory">Inventory with equipment slots.</param>
    /// <param name="selectedHotbarSlot">Held hotbar slot (<see cref="byte.MaxValue"/> = none).</param>
    /// <returns>The totals.</returns>
    public GemBonus Sum(DefinitionRegistry<uint, ItemArchetype> items, InventoryContainer inventory, byte selectedHotbarSlot)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(inventory);
        GemBonus bonus = default;
        for (int slot = PlayerInventoryLayout.HeadSlot; slot <= PlayerInventoryLayout.FeetSlot && slot < inventory.Capacity; slot++)
        {
            this.AddItem(ref bonus, inventory.GetSlot(slot), inWeapon: false);
        }

        if (selectedHotbarSlot < PlayerInventoryLayout.HotbarCount && selectedHotbarSlot < inventory.Capacity)
        {
            ItemSlot held = inventory.GetSlot(selectedHotbarSlot);
            if (!held.Sockets.IsEmpty && items.TryGet(held.ItemId, out ItemArchetype? def) && def.Category == ItemCategory.Weapon)
            {
                this.AddItem(ref bonus, held, inWeapon: true);
            }
        }

        return bonus;
    }

    /// <summary>Parses, validates and compiles a <c>gems.json</c> document.</summary>
    /// <param name="json">Document text.</param>
    /// <param name="items">Item catalog the sockets and the gem items are resolved against.</param>
    /// <returns>The catalog.</returns>
    /// <exception cref="InvalidDataException">Thrown when the document is malformed or inconsistent.</exception>
    public static GemCatalog LoadFromJson(string json, ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(json);
        ArgumentNullException.ThrowIfNull(items);
        return GemCatalogCompiler.Compile(json, items);
    }

    private void AddItem(ref GemBonus bonus, in ItemSlot slot, bool inWeapon)
    {
        if (slot.IsEmpty || slot.Sockets.IsEmpty)
        {
            return;
        }

        int count = this.GetSocketCount(slot.ItemId);
        for (int i = 0; i < count; i++)
        {
            (GemStat stat, float value) = this.GetEffect(slot.Sockets[i], inWeapon);
            bonus.Add(stat, value);
        }
    }
}
