// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.BalanceSim;

/// <summary>
/// The character's stored materials (bank and bag together), with lifetime counters per item: how many units were
/// obtained (drops, veins, crafted byproducts), consumed (recipes, forge, enchant) and sold.
/// </summary>
internal sealed class Stockpile
{
    private readonly Dictionary<uint, long> _count = [];
    private readonly Dictionary<uint, long> _obtained = [];
    private readonly Dictionary<uint, long> _consumed = [];
    private readonly Dictionary<uint, long> _sold = [];

    /// <summary>Gets every item id ever obtained.</summary>
    public IEnumerable<uint> ObtainedItems => _obtained.Keys;

    /// <summary>Gets the units held.</summary>
    /// <param name="itemId">Item id.</param>
    /// <returns>Units.</returns>
    public long Count(uint itemId) => _count.GetValueOrDefault(itemId);

    /// <summary>Adds obtained units.</summary>
    /// <param name="itemId">Item id.</param>
    /// <param name="quantity">Units.</param>
    public void Obtain(uint itemId, long quantity)
    {
        if (quantity <= 0)
        {
            return;
        }

        _count[itemId] = this.Count(itemId) + quantity;
        _obtained[itemId] = _obtained.GetValueOrDefault(itemId) + quantity;
    }

    /// <summary>Removes units used by a craft or upgrade.</summary>
    /// <param name="itemId">Item id.</param>
    /// <param name="quantity">Units.</param>
    public void Consume(uint itemId, long quantity)
    {
        long held = this.Count(itemId);
        if (quantity > held)
        {
            throw new InvalidOperationException($"Consuming {quantity} of item {itemId} with only {held} held.");
        }

        _count[itemId] = held - quantity;
        _consumed[itemId] = _consumed.GetValueOrDefault(itemId) + quantity;
    }

    /// <summary>Removes units sold to a vendor.</summary>
    /// <param name="itemId">Item id.</param>
    /// <param name="quantity">Units.</param>
    public void Sell(uint itemId, long quantity)
    {
        _count[itemId] = this.Count(itemId) - quantity;
        _sold[itemId] = _sold.GetValueOrDefault(itemId) + quantity;
    }

    /// <summary>Gets lifetime units obtained.</summary>
    /// <param name="itemId">Item id.</param>
    /// <returns>Units.</returns>
    public long Obtained(uint itemId) => _obtained.GetValueOrDefault(itemId);

    /// <summary>Gets lifetime units consumed.</summary>
    /// <param name="itemId">Item id.</param>
    /// <returns>Units.</returns>
    public long Consumed(uint itemId) => _consumed.GetValueOrDefault(itemId);

    /// <summary>Gets lifetime units sold.</summary>
    /// <param name="itemId">Item id.</param>
    /// <returns>Units.</returns>
    public long Sold(uint itemId) => _sold.GetValueOrDefault(itemId);

    /// <summary>Gets the held units of every item.</summary>
    /// <returns>Item id and units, positive counts only.</returns>
    public List<(uint ItemId, long Count)> Held()
    {
        List<(uint, long)> held = [];
        foreach ((uint id, long count) in _count)
        {
            if (count > 0)
            {
                held.Add((id, count));
            }
        }

        held.Sort(static (a, b) => a.Item1.CompareTo(b.Item1));
        return held;
    }
}
