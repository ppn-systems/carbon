// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Contracts.Items.Inventory;
using Carbon.Items.Sets;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;

namespace Carbon.BalanceSim;

/// <summary>
/// The gear the simulated character works through: per tier, the best armour piece of each slot (stat budget: DEF
/// counts double, HP and MP half) and the hardest-hitting weapon — the same kit the gear grind test (prompt #13) prices.
/// </summary>
internal sealed class GearLadder
{
    /// <summary>The slots the character fills.</summary>
    public static readonly EquipmentSlotKind[] Slots =
    [
        EquipmentSlotKind.MainHand, EquipmentSlotKind.Chest, EquipmentSlotKind.Legs, EquipmentSlotKind.Head, EquipmentSlotKind.Feet,
    ];

    private readonly ItemCatalogEntry?[,] _kit;
    private readonly ItemCatalogEntry[][] _options;

    public GearLadder(ItemCatalog items, int targetLevel, ItemSetCatalog? sets = null)
    {
        ArgumentNullException.ThrowIfNull(items);
        ItemCatalogEntry[] all = items.All.ToArray();
        this.TierCount = all.Where(i => i.Category is ItemCategory.Weapon or ItemCategory.Armor).Max(i => i.Tier);
        _kit = new ItemCatalogEntry?[this.TierCount + 1, Slots.Length];
        _options = new ItemCatalogEntry[(this.TierCount + 1) * Slots.Length][];
        this.RequiredLevel = new int[this.TierCount + 2];
        for (int tier = 1; tier <= this.TierCount; tier++)
        {
            for (int s = 0; s < Slots.Length; s++)
            {
                EquipmentSlotKind slot = Slots[s];
                ItemCatalogEntry[] options = slot == EquipmentSlotKind.MainHand
                    ? [.. all.Where(i => i.Category == ItemCategory.Weapon && i.Tier == tier).OrderByDescending(i => i.BaseDamage).ThenByDescending(i => i.BasePrice)]
                    : [.. all.Where(i => i.Category == ItemCategory.Armor && i.Tier == tier && i.EquipSlot == slot)
                        // A set piece first (ADR-087): the simulated player wears the whole set.
                        .OrderByDescending(i => sets?.TryGetByItem(i.Id, out _) == true).ThenByDescending(StatBudget).ThenByDescending(i => i.BasePrice)];
                _options[(tier * Slots.Length) + s] = options;
                _kit[tier, s] = options.Length > 0 ? options[0] : null;
                this.RequiredLevel[tier] = Math.Max(this.RequiredLevel[tier], _kit[tier, s]?.RequiredLevel ?? 0);
            }
        }

        this.RequiredLevel[this.TierCount + 1] = targetLevel + 1;
    }

    /// <summary>Gets the highest tier.</summary>
    public int TierCount { get; }

    /// <summary>Gets the required level of each tier's kit (its highest piece); index <c>TierCount + 1</c> closes the last band.</summary>
    public int[] RequiredLevel { get; }

    /// <summary>Stat budget of an armour piece: DEF counts double, HP and MP half.</summary>
    /// <param name="item">Item.</param>
    /// <returns>Budget.</returns>
    public static double StatBudget(ItemCatalogEntry item) => (2d * item.ArmorDefense) + (0.5d * (item.BonusHealth + item.BonusMana));

    /// <summary>Gets the kit item of a tier and slot.</summary>
    /// <param name="tier">Tier.</param>
    /// <param name="slotIndex">Index into <see cref="Slots"/>.</param>
    /// <returns>The item, or <see langword="null"/> when the tier has none for the slot.</returns>
    public ItemCatalogEntry? Kit(int tier, int slotIndex) => _kit[tier, slotIndex];

    /// <summary>Gets every item of a tier and slot, best first (a player wears whichever it can make).</summary>
    /// <param name="tier">Tier.</param>
    /// <param name="slotIndex">Index into <see cref="Slots"/>.</param>
    /// <returns>The items.</returns>
    public IReadOnlyList<ItemCatalogEntry> Candidates(int tier, int slotIndex) => _options[(tier * Slots.Length) + slotIndex];

    /// <summary>Gets the band end of a tier (the next tier's required level − 1).</summary>
    /// <param name="tier">Tier.</param>
    /// <returns>Last level of the band.</returns>
    public int BandEnd(int tier) => this.RequiredLevel[tier + 1] - 1;

    /// <summary>Gets the tier whose band holds <paramref name="level"/>.</summary>
    /// <param name="level">Level.</param>
    /// <returns>Tier.</returns>
    public int TierAt(int level)
    {
        int tier = 1;
        for (int t = 1; t <= this.TierCount; t++)
        {
            if (this.RequiredLevel[t] <= level)
            {
                tier = t;
            }
        }

        return tier;
    }
}
