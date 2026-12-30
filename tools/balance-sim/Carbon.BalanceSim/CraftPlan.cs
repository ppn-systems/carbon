// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.BalanceSim;

/// <summary>A dry-run acquisition: what it takes from the stockpile, buys, crafts and pays.</summary>
internal sealed class CraftPlan
{
    private readonly Stockpile _stock;
    private Dictionary<uint, long> _taken = [];
    private Dictionary<uint, long> _produced = [];
    private Dictionary<uint, long> _bought = [];

    public CraftPlan(Stockpile stock) => _stock = stock;

    /// <summary>Gets or sets the station fees.</summary>
    public long FeeGold { get; set; }

    /// <summary>Gets the vendor gold.</summary>
    public long VendorGold { get; private set; }

    /// <summary>Gets the total gold.</summary>
    public long Gold => this.FeeGold + this.VendorGold;

    /// <summary>Gets or sets the furnace seconds.</summary>
    public double FurnaceSeconds { get; set; }

    /// <summary>Gets or sets the number of crafts.</summary>
    public long Crafts { get; set; }

    /// <summary>Gets or sets the first material with no route (a drop the character does not have yet), or 0.</summary>
    public uint Missing { get; set; }

    /// <summary>Gets the units still free for this plan.</summary>
    /// <param name="itemId">Item id.</param>
    /// <returns>Units.</returns>
    public long Available(uint itemId) => _stock.Count(itemId) - _taken.GetValueOrDefault(itemId) + _produced.GetValueOrDefault(itemId);

    /// <summary>Takes units for the plan.</summary>
    /// <param name="itemId">Item id.</param>
    /// <param name="quantity">Units.</param>
    public void Take(uint itemId, long quantity) => _taken[itemId] = _taken.GetValueOrDefault(itemId) + quantity;

    /// <summary>Adds units produced beyond what was asked (they become available).</summary>
    /// <param name="itemId">Item id.</param>
    /// <param name="quantity">Units.</param>
    public void Produce(uint itemId, long quantity)
    {
        if (quantity > 0)
        {
            _produced[itemId] = _produced.GetValueOrDefault(itemId) + quantity;
        }
    }

    /// <summary>Buys units from the vendor.</summary>
    /// <param name="itemId">Item id.</param>
    /// <param name="quantity">Units.</param>
    /// <param name="gold">Total price.</param>
    public void Buy(uint itemId, long quantity, long gold)
    {
        _bought[itemId] = _bought.GetValueOrDefault(itemId) + quantity;
        this.VendorGold += gold;
    }

    /// <summary>Gets whether committing this plan leaves at least <paramref name="floor"/> units of every consumed resource in the stockpile.</summary>
    public bool KeepsResourceFloor(Carbon.Items.Definitions.ItemCatalog items, long floor)
    {
        foreach ((uint id, long taken) in _taken)
        {
            if (taken <= 0 || !items.TryGet(id, out Carbon.Items.Definitions.ItemCatalogEntry? item) || item.Category != Carbon.Contracts.Items.Inventory.ItemCategory.Resource)
            {
                continue;
            }

            long remaining = _stock.Count(id) - taken + _produced.GetValueOrDefault(id);
            if (remaining < floor)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Applies the plan to the stockpile (the caller has charged <see cref="Gold"/>).</summary>
    public void Commit()
    {
        // Produced units first stand in for taken ones of the same item, so a byproduct used later in the plan is
        // never counted as both obtained and consumed.
        foreach ((uint id, long produced) in _produced)
        {
            long taken = _taken.GetValueOrDefault(id);
            long netUse = Math.Min(produced, taken);
            _taken[id] = taken - netUse;
            _stock.Obtain(id, produced - netUse);
        }

        foreach ((uint id, long taken) in _taken)
        {
            if (taken > 0)
            {
                _stock.Consume(id, taken);
            }
        }
    }

    /// <summary>Saves the plan state before trying a recipe.</summary>
    /// <returns>The saved state.</returns>
    public Mark Save() => new(new(_taken), new(_produced), new(_bought), this.FeeGold, this.VendorGold, this.FurnaceSeconds, this.Crafts, this.Missing);

    /// <summary>Restores a saved state.</summary>
    /// <param name="mark">State from <see cref="Save"/>.</param>
    public void Restore(Mark mark)
    {
        ArgumentNullException.ThrowIfNull(mark);
        _taken = mark.Taken;
        _produced = mark.Produced;
        _bought = mark.Bought;
        this.FeeGold = mark.FeeGold;
        this.VendorGold = mark.VendorGold;
        this.FurnaceSeconds = mark.FurnaceSeconds;
        this.Crafts = mark.Crafts;
        this.Missing = mark.Missing;
    }

    /// <summary>Saved plan state.</summary>
    /// <param name="Taken">Taken units.</param>
    /// <param name="Produced">Produced units.</param>
    /// <param name="Bought">Bought units.</param>
    /// <param name="FeeGold">Fees.</param>
    /// <param name="VendorGold">Vendor gold.</param>
    /// <param name="FurnaceSeconds">Furnace seconds.</param>
    /// <param name="Crafts">Crafts.</param>
    /// <param name="Missing">First missing material id.</param>
    internal sealed record Mark(
        Dictionary<uint, long> Taken,
        Dictionary<uint, long> Produced,
        Dictionary<uint, long> Bought,
        long FeeGold,
        long VendorGold,
        double FurnaceSeconds,
        long Crafts,
        uint Missing);
}
