// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.World.Commerce;

/// <summary>The stack a player moves between their bag and a slot of a chest or a furnace.</summary>
/// <param name="Take"><see langword="true"/> to take into the bag, <see langword="false"/> to put from the bag.</param>
/// <param name="BagSlot">Zero-based bag slot, or <see cref="ushort.MaxValue"/> for the first free one when taking from a chest.</param>
/// <param name="Quantity">Units to move; 0 moves the whole stack.</param>
/// <param name="ExpectedItemId">Item id the client saw in the source slot.</param>
public readonly record struct SlotTransfer(bool Take, ushort BagSlot, ushort Quantity, ushort ExpectedItemId);
