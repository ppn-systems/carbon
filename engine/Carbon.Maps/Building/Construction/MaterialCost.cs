// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Maps.Building.Construction;

/// <summary>
/// One material requirement of a structure: an item id from the item catalog and a quantity.
/// </summary>
/// <param name="ItemId">Item id string (e.g. <c>planks</c>, <c>stone_brick</c>).</param>
/// <param name="Quantity">Units required.</param>
public readonly record struct MaterialCost(string ItemId, int Quantity)
{
    /// <summary>Gets the units given back for this cost, rounded down.</summary>
    /// <param name="share">The share of the quantity that comes back, 0 to 1.</param>
    public int Refund(float share) => (int)MathF.Floor(this.Quantity * share);
}
