// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Definitions;

/// <summary>The room a bag needs before it opens, told the same way by the server and the client (ADR-230 D3).</summary>
public static class ItemBagRoom
{
    /// <summary>Gets whether the largest draw of a bag fits.</summary>
    /// <param name="emptySlots">Empty slots of the inventory's bag.</param>
    /// <param name="heldCount">Bags in the slot in hand: the last one frees its slot.</param>
    /// <param name="places">What the item asks for (<see cref="ItemArchetype.BagPlaces"/>).</param>
    public static bool Fits(int emptySlots, int heldCount, int places) => emptySlots + (heldCount == 1 ? 1 : 0) >= places;
}
