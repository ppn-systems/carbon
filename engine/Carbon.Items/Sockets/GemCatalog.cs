// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Text.Json;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Serialization;
using Carbon.Items.Sockets.Config;

namespace Carbon.Items.Sockets;

/// <summary>
/// The validated gem rules compiled from <c>gems.json</c> (ADR-093): which items have sockets, what each gem gives in a
/// weapon or in armor, and what the forge charges. Compiled once per config load; reading it allocates nothing.
/// </summary>
public sealed class GemCatalog
{
    private const int EffectCount = Gem.MaxCode * 2;

    private readonly FrozenDictionary<uint, byte> _socketsByItem;
    private readonly ImmutableArray<(GemStat Stat, float Value)> _effects;
    private readonly long _insertGoldPerTier;
    private readonly int _removeCostMultiplier;

    private GemCatalog(
        Dictionary<uint, byte> socketsByItem,
        ImmutableArray<(GemStat Stat, float Value)> effects,
        long insertGoldPerTier,
        int removeCostMultiplier,
        uint roughGemItemId,
        int combineCount)
    {
        _socketsByItem = socketsByItem.ToFrozenDictionary();
        _effects = effects;
        _insertGoldPerTier = insertGoldPerTier;
        _removeCostMultiplier = removeCostMultiplier;
        this.RoughGemItemId = roughGemItemId;
        this.CombineCount = combineCount;
    }

    /// <summary>Gets a catalog without sockets or gems.</summary>
    public static GemCatalog Empty { get; } = new([], [], 0L, 0, 0U, 0);

    /// <summary>Gets the item a gem is cut from (0 when there are no gems).</summary>
    public uint RoughGemItemId { get; }

    /// <summary>Gets how many equal gems combine into one of the next level.</summary>
    public int CombineCount { get; }

    /// <summary>Gets how many sockets <paramref name="itemId"/> has.</summary>
    /// <param name="itemId">Item id.</param>
    /// <returns><c>0</c> to <see cref="ItemSockets.Capacity"/>.</returns>
    public int GetSocketCount(uint itemId) => _socketsByItem.TryGetValue(itemId, out byte count) ? count : 0;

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

    /// <summary>
    /// Sums the gems of the worn armor and of the held item when it is a weapon. <see cref="GemStat.ArmorPercent"/> is per
    /// piece and is read with <see cref="GetArmorPercent"/>.
    /// </summary>
    /// <param name="rules">Item rules.</param>
    /// <param name="inventory">Inventory with equipment slots.</param>
    /// <param name="selectedHotbarSlot">Held hotbar slot (<see cref="byte.MaxValue"/> = none).</param>
    /// <returns>The totals.</returns>
    public GemBonus Sum(ItemRules rules, InventoryContainer inventory, byte selectedHotbarSlot)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(inventory);
        GemBonus bonus = default;
        for (int slot = PlayerInventoryLayout.HeadSlot; slot <= PlayerInventoryLayout.FeetSlot && slot < inventory.Capacity; slot++)
        {
            this.AddItem(ref bonus, inventory.GetSlot(slot), inWeapon: false);
        }

        if (selectedHotbarSlot < PlayerInventoryLayout.HotbarCount && selectedHotbarSlot < inventory.Capacity)
        {
            ItemSlot held = inventory.GetSlot(selectedHotbarSlot);
            if (!held.Sockets.IsEmpty && rules.Items.TryGet(held.ItemId, out ItemArchetype? def) && def.Category == ItemCategory.Weapon)
            {
                this.AddItem(ref bonus, held, inWeapon: true);
            }
        }

        return bonus;
    }

    /// <summary>Parses, validates and compiles a <c>gems.json</c> document.</summary>
    /// <param name="json">Document text.</param>
    /// <param name="items">Item catalog the sockets and the rough gem are resolved against.</param>
    /// <returns>The catalog.</returns>
    /// <exception cref="InvalidDataException">Thrown when the document is malformed or inconsistent.</exception>
    public static GemCatalog LoadFromJson(string json, ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(json);
        ArgumentNullException.ThrowIfNull(items);
        GemDocument? document;
        try
        {
            document = JsonSerializer.Deserialize(json, ItemsJsonContext.Default.GemDocument);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"gems.json is malformed: {ex.Message}", ex);
        }

        if (document is null)
        {
            throw Fail("is empty.");
        }

        if (document.InsertGoldPerTier < 0L || document.InsertGoldPerTier > 1_000_000L ||
            document.RemoveCostMultiplier is < 1 or > 100 || document.CombineCount is < 2 or > 99)
        {
            throw Fail("needs insertGoldPerTier >= 0, removeCostMultiplier >= 1 and combineCount >= 2.");
        }

        if (!items.TryGetByCode(document.RoughGem, out ItemCatalogEntry? rough))
        {
            throw Fail($"names unknown rough gem '{document.RoughGem}'.");
        }

        for (uint id = Gem.FirstItemId; id < Gem.FirstItemId + Gem.MaxCode; id++)
        {
            if (!items.TryGet(id, out _))
            {
                throw Fail($"needs gem item {id} in items.json.");
            }
        }

        return new GemCatalog(
            CompileSockets(document.SocketsByTier, items),
            CompileEffects(document.Gems),
            document.InsertGoldPerTier,
            document.RemoveCostMultiplier,
            rough.Id,
            document.CombineCount);
    }

    private static Dictionary<uint, byte> CompileSockets(IReadOnlyList<int> byTier, ItemCatalog items)
    {
        if (byTier is null || byTier.Count == 0)
        {
            throw Fail("has no socketsByTier.");
        }

        foreach (int count in byTier)
        {
            if (count is < 0 or > ItemSockets.Capacity)
            {
                throw Fail($"allows 0 to {ItemSockets.Capacity} sockets per tier.");
            }
        }

        Dictionary<uint, byte> sockets = [];
        foreach (ItemCatalogEntry item in items.All)
        {
            if (item.Category is not (ItemCategory.Weapon or ItemCategory.Armor))
            {
                continue;
            }

            int count = byTier[Math.Clamp(item.Tier, 1, byTier.Count) - 1];
            if (count > 0)
            {
                sockets[item.Id] = (byte)count;
            }
        }

        return sockets;
    }

    private static ImmutableArray<(GemStat Stat, float Value)> CompileEffects(IReadOnlyList<GemEntryDefinition> entries)
    {
        if (entries is null || entries.Count != Gem.Kinds)
        {
            throw Fail($"needs exactly {Gem.Kinds} gems.");
        }

        (GemStat Stat, float Value)[] effects = new (GemStat, float)[EffectCount];
        HashSet<GemKind> seen = [];
        foreach (GemEntryDefinition entry in entries)
        {
            if (entry is null || !Enum.IsDefined(entry.Kind) || !seen.Add(entry.Kind))
            {
                throw Fail("needs every gem kind once.");
            }

            for (int side = 0; side < 2; side++)
            {
                GemEffectDefinition? effect = side == 0 ? entry.Weapon : entry.Armor;
                if (effect is null || effect.Stat == GemStat.None || !Enum.IsDefined(effect.Stat) || effect.Values?.Count != Gem.Levels)
                {
                    throw Fail($"gem '{entry.Kind}' needs a stat and {Gem.Levels} values for weapon and armor.");
                }

                for (int level = 1; level <= Gem.Levels; level++)
                {
                    float value = effect.Values[level - 1];
                    if (!(value > 0f && value <= 100f))
                    {
                        throw Fail($"gem '{entry.Kind}' has a value outside (0, 100].");
                    }

                    effects[((Gem.Of(entry.Kind, level).Code - 1) * 2) + side] = (effect.Stat, value);
                }
            }
        }

        return [.. effects];
    }

    private static InvalidDataException Fail(string message) => new($"gems.json: {message}");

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
