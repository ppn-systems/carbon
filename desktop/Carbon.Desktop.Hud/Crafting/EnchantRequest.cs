// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Forge;
using Carbon.Desktop.Abstractions.World.Crafting;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>An enchanting action the player confirmed (ADR-052).</summary>
/// <param name="SlotIndex">The item's slot.</param>
/// <param name="Action">The action.</param>
/// <param name="ScrollItemId">The scroll to spend.</param>
/// <param name="LineIndex">The line a cleanse or reroll targets.</param>
internal sealed record EnchantRequest(ushort SlotIndex, EnchantAction Action, ushort ScrollItemId, byte LineIndex) : IForgeRequest
{
    public bool TrySend(IForgeSession forge) => this.ScrollItemId != 0 && forge.TryEnchant(this.SlotIndex, this.Action, this.ScrollItemId, this.LineIndex);
}
