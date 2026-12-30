// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World.Crafting;
using Carbon.Desktop.Hud.Crafting.Forge;
using Carbon.Economy.Enchanting;

namespace Carbon.Desktop.Hud.Crafting.Enchanting;

/// <summary>An enchanting action the player confirmed (ADR-052).</summary>
/// <param name="SlotIndex">The item's slot.</param>
/// <param name="Action">The action.</param>
/// <param name="ScrollItemId">The scroll to spend.</param>
/// <param name="LineIndex">The line a cleanse or reroll targets.</param>
internal sealed record EnchantRequest(ushort SlotIndex, EnchantAction Action, ushort ScrollItemId, byte LineIndex) : IForgeRequest
{
    public bool TrySend(IForgeSession forge) => this.ScrollItemId != 0 && this.Action switch
    {
        EnchantAction.Enchant => forge.TryEnchant(this.SlotIndex, this.ScrollItemId),
        EnchantAction.Cleanse => forge.TryCleanse(this.SlotIndex, this.ScrollItemId, this.LineIndex),
        EnchantAction.Reroll => forge.TryReroll(this.SlotIndex, this.ScrollItemId, this.LineIndex),
        _ => throw new InvalidOperationException($"No request for {this.Action}."),
    };
}
