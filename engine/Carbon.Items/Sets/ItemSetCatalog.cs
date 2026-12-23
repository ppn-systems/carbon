// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Text.Json;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Serialization;
using Carbon.Items.Sets.Config;

namespace Carbon.Items.Sets;

/// <summary>
/// The validated armor sets compiled from <c>item_sets.json</c> (ADR-087). Compiled once per config load; reading the
/// worn bonuses allocates nothing.
/// </summary>
public sealed class ItemSetCatalog
{
    private const int ArmorSlotCount = PlayerInventoryLayout.FeetSlot - PlayerInventoryLayout.HeadSlot + 1;

    private readonly ImmutableArray<ItemSetDefinition> _sets;
    private readonly FrozenDictionary<uint, int> _setByItem;

    private ItemSetCatalog(ImmutableArray<ItemSetDefinition> sets, Dictionary<uint, int> setByItem)
    {
        _sets = sets;
        _setByItem = setByItem.ToFrozenDictionary();
    }

    /// <summary>Gets a catalog without sets.</summary>
    public static ItemSetCatalog Empty { get; } = new([], []);

    /// <summary>Gets every set in file order.</summary>
    public ReadOnlySpan<ItemSetDefinition> All => _sets.AsSpan();

    /// <summary>Looks up the set <paramref name="itemId"/> belongs to.</summary>
    /// <param name="itemId">Item id.</param>
    /// <param name="set">The set when the item is a member.</param>
    /// <returns><see langword="true"/> when it is a member.</returns>
    public bool TryGetByItem(uint itemId, [MaybeNullWhen(false)] out ItemSetDefinition set)
    {
        if (_setByItem.TryGetValue(itemId, out int index))
        {
            set = _sets[index];
            return true;
        }

        set = null;
        return false;
    }

    /// <summary>Counts the pieces of <paramref name="set"/> in the four armor slots.</summary>
    /// <param name="set">Set.</param>
    /// <param name="inventory">Inventory with equipment slots.</param>
    /// <returns>Worn pieces.</returns>
    public static int CountWorn(ItemSetDefinition set, InventoryContainer inventory)
    {
        ArgumentNullException.ThrowIfNull(set);
        ArgumentNullException.ThrowIfNull(inventory);
        int worn = 0;
        for (int slot = PlayerInventoryLayout.HeadSlot; slot <= PlayerInventoryLayout.FeetSlot && slot < inventory.Capacity; slot++)
        {
            ItemSlot piece = inventory.GetSlot(slot);
            if (!piece.IsEmpty && set.ItemIds.Contains(piece.ItemId))
            {
                worn++;
            }
        }

        return worn;
    }

    /// <summary>
    /// Sums the bonuses of every threshold the worn armor reaches. A piece counts where its own stats do: while it is in
    /// its equipment slot (a broken item is destroyed, and equip level locks are retired).
    /// </summary>
    /// <param name="inventory">Inventory with equipment slots.</param>
    /// <returns>The totals.</returns>
    public ItemSetBonus Sum(InventoryContainer inventory)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ItemSetBonus bonus = default;
        Span<int> worn = stackalloc int[ArmorSlotCount];
        for (int i = 0; i < ArmorSlotCount; i++)
        {
            int slot = PlayerInventoryLayout.HeadSlot + i;
            ItemSlot piece = slot < inventory.Capacity ? inventory.GetSlot(slot) : ItemSlot.Empty;
            worn[i] = !piece.IsEmpty && _setByItem.TryGetValue(piece.ItemId, out int index) ? index : -1;
        }

        for (int i = 0; i < ArmorSlotCount; i++)
        {
            int index = worn[i];
            if (index < 0 || worn[..i].Contains(index))
            {
                continue;
            }

            int pieces = worn[i..].Count(index);
            ImmutableArray<ItemSetThreshold> thresholds = _sets[index].Thresholds;
            for (int t = 0; t < thresholds.Length; t++)
            {
                if (pieces >= thresholds[t].Pieces)
                {
                    bonus.Add(thresholds[t].Stat, thresholds[t].Value);
                }
            }
        }

        return bonus;
    }

    /// <summary>Parses, validates and compiles an <c>item_sets.json</c> document.</summary>
    /// <param name="json">Document text.</param>
    /// <param name="items">Item catalog the members are resolved against.</param>
    /// <returns>The catalog.</returns>
    /// <exception cref="InvalidDataException">Thrown when the document is malformed or inconsistent.</exception>
    public static ItemSetCatalog LoadFromJson(string json, ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(json);
        ArgumentNullException.ThrowIfNull(items);
        ItemSetDocument? document;
        try
        {
            document = JsonSerializer.Deserialize(json, ItemsJsonContext.Default.ItemSetDocument);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"item_sets.json is malformed: {ex.Message}", ex);
        }

        IReadOnlyList<ItemSetEntryDefinition> entries = document?.Sets ?? throw Fail("has no sets list.");
        ImmutableArray<ItemSetDefinition>.Builder sets = ImmutableArray.CreateBuilder<ItemSetDefinition>(entries.Count);
        Dictionary<uint, int> setByItem = [];
        HashSet<string> ids = new(StringComparer.Ordinal);
        foreach (ItemSetEntryDefinition entry in entries)
        {
            if (entry is null || string.IsNullOrWhiteSpace(entry.Id) || !ids.Add(entry.Id))
            {
                throw Fail("every set needs a unique id.");
            }

            ImmutableArray<uint> members = CompileMembers(entry, items);
            foreach (uint member in members)
            {
                if (!setByItem.TryAdd(member, sets.Count))
                {
                    throw Fail($"set '{entry.Id}' shares an item with another set.");
                }
            }

            sets.Add(new ItemSetDefinition(entry.Id, entry.Name, members, CompileThresholds(entry, members.Length)));
        }

        return new ItemSetCatalog(sets.ToImmutable(), setByItem);
    }

    private static ImmutableArray<uint> CompileMembers(ItemSetEntryDefinition entry, ItemCatalog items)
    {
        IReadOnlyList<string> codes = entry.Members ?? [];
        if (codes.Count < 2)
        {
            throw Fail($"set '{entry.Id}' needs at least two members.");
        }

        ImmutableArray<uint>.Builder members = ImmutableArray.CreateBuilder<uint>(codes.Count);
        HashSet<EquipmentSlotKind> slots = [];
        foreach (string code in codes)
        {
            if (code is null || !items.TryGetByCode(code, out ItemCatalogEntry? item))
            {
                throw Fail($"set '{entry.Id}' names unknown item '{code}'.");
            }

            if (item.Category != ItemCategory.Armor ||
                item.EquipSlot is not (EquipmentSlotKind.Head or EquipmentSlotKind.Chest or EquipmentSlotKind.Legs or EquipmentSlotKind.Feet))
            {
                throw Fail($"set '{entry.Id}' member '{code}' is not armor.");
            }

            if (!slots.Add(item.EquipSlot))
            {
                throw Fail($"set '{entry.Id}' has two members for the {item.EquipSlot} slot.");
            }

            members.Add(item.Id);
        }

        return members.ToImmutable();
    }

    private static ImmutableArray<ItemSetThreshold> CompileThresholds(ItemSetEntryDefinition entry, int memberCount)
    {
        IReadOnlyList<ItemSetBonusDefinition> bonuses = entry.Bonuses ?? [];
        if (bonuses.Count == 0)
        {
            throw Fail($"set '{entry.Id}' has no bonuses.");
        }

        List<ItemSetThreshold> thresholds = new(bonuses.Count);
        foreach (ItemSetBonusDefinition bonus in bonuses)
        {
            if (bonus is null || bonus.Pieces < 2 || bonus.Pieces > memberCount)
            {
                throw Fail($"set '{entry.Id}' has a bonus outside 2..{memberCount} pieces.");
            }

            if (bonus.Stat == ItemSetStat.None || !Enum.IsDefined(bonus.Stat) || !(bonus.Value > 0f && bonus.Value <= 100f))
            {
                throw Fail($"set '{entry.Id}' has a bonus without a known stat and a percent in (0, 100].");
            }

            thresholds.Add(new ItemSetThreshold(bonus.Pieces, bonus.Stat, bonus.Value));
        }

        thresholds.Sort(static (a, b) => a.Pieces.CompareTo(b.Pieces));
        return [.. thresholds];
    }

    private static InvalidDataException Fail(string message) => new($"item_sets.json: {message}");
}
