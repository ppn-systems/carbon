// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Forge;
using Carbon.Economy.Enchanting;

namespace Carbon.Desktop.Abstractions.World.Views;

/// <summary>The last Enchanting panel result the server sent (ADR-052), for the panel's result effect.</summary>
/// <param name="Error"><see cref="EnchantError.None"/> when the action ran.</param>
/// <param name="Action">The action.</param>
/// <param name="SlotIndex">The item's slot.</param>
/// <param name="LineIndex">The line added, removed or re-rolled.</param>
/// <param name="EnchantId">The line's enchant id.</param>
/// <param name="Rank">The line's rank afterwards (0 after a cleanse).</param>
public readonly record struct EnchantOutcomeView(
    EnchantError Error,
    EnchantAction Action,
    ushort SlotIndex,
    byte LineIndex,
    byte EnchantId,
    byte Rank)
{
    /// <summary>Gets a value indicating whether the action ran.</summary>
    public bool Succeeded => this.Error == EnchantError.None;
}
