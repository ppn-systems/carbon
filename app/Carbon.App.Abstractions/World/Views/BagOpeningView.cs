// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Bags;

namespace Carbon.App.Abstractions.World.Views;

/// <summary>The last bag the server told the player they opened (ADR-230 D7).</summary>
/// <param name="Serial">Rises with each opening, from 1.</param>
/// <param name="BagItemId">The bag.</param>
/// <param name="Drops">What came out; it is in the player's bag already.</param>
/// <param name="Passing">Other things the bag can hold, as pictures.</param>
public sealed record BagOpeningView(uint Serial, ushort BagItemId, ItemBagDropWire[] Drops, ushort[] Passing);
