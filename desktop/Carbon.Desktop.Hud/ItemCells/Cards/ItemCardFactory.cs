// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;

namespace Carbon.Desktop.Hud.ItemCells.Cards;

/// <summary>
/// Makes the item cards of the HUD over the ports a card reads, so that a part which only shows a card does not name them.
/// </summary>
internal sealed class ItemCardFactory(IWorldCombatView combat, IWorldInventoryView inventory)
{
    /// <summary>Makes a card of its own, with its own fade and place.</summary>
    /// <param name="showValue">Whether the card says what the item is worth.</param>
    /// <param name="comparesHeld">Whether the card compares the item with what the hero holds.</param>
    public ItemCardPopup Card(bool showValue = true, bool comparesHeld = true) => new(combat, inventory, showValue, comparesHeld);
}
