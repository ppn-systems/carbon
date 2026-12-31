// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Enchanting;

/// <summary>The enchanting a player asks for.</summary>
/// <param name="SlotIndex">Slot of the item.</param>
/// <param name="ExpectedItemId">The item the client saw in the slot (0 = any).</param>
/// <param name="Action">What to do.</param>
/// <param name="ScrollItemId">Scroll to spend.</param>
/// <param name="LineIndex">Line a cleanse or reroll targets.</param>
public readonly record struct EnchantOrder(int SlotIndex, uint ExpectedItemId, EnchantAction Action, uint ScrollItemId, int LineIndex = 0);
