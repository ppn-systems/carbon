// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;

namespace Carbon.Desktop.Rendering.Hud.Crafting;

/// <summary>An Enchanting panel action the player confirmed (ADR-052), for the scene to send.</summary>
/// <param name="SlotIndex">The item's slot.</param>
/// <param name="Action">The action.</param>
/// <param name="ScrollItemId">The scroll to spend.</param>
/// <param name="LineIndex">The line a cleanse or reroll targets.</param>
public readonly record struct EnchantRequest(ushort SlotIndex, EnchantAction Action, ushort ScrollItemId, byte LineIndex)
{
    /// <summary>Gets a value indicating whether there is something to send.</summary>
    public bool IsValid => this.ScrollItemId != 0;
}
