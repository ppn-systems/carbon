// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Forge;

namespace Carbon.Economy.Enchanting;

/// <summary>What one Enchanting panel action did (ADR-052).</summary>
/// <param name="Error"><see cref="EnchantError.None"/> when it ran; otherwise why it was refused (nothing spent).</param>
/// <param name="Action">The action.</param>
/// <param name="ItemId">The enchanted item.</param>
/// <param name="LineIndex">The line added, removed or re-rolled.</param>
/// <param name="EnchantId">The line's enchant id.</param>
/// <param name="Rank">The line's rank afterwards (0 for a cleanse).</param>
/// <param name="GoldSpent">Gold charged.</param>
public readonly record struct EnchantAttempt(
    EnchantError Error,
    EnchantAction Action,
    uint ItemId,
    byte LineIndex,
    byte EnchantId,
    byte Rank,
    long GoldSpent)
{
    /// <summary>Gets a value indicating whether the action ran.</summary>
    public bool IsOk => this.Error == EnchantError.None;

    /// <summary>Creates a refusal.</summary>
    /// <param name="error">Why.</param>
    /// <param name="action">The action.</param>
    /// <returns>The refusal.</returns>
    public static EnchantAttempt Refused(EnchantError error, EnchantAction action) => new(error, action, 0U, 0, 0, 0, 0L);
}
