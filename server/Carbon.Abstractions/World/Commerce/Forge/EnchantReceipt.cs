// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Forge;

namespace Carbon.Abstractions.World.Commerce.Forge;

/// <summary>
/// The outcome of one tick-queued Enchanting panel action (ADR-052), carried back to the handler in
/// <see cref="WorldMutationOutcome.Revision"/> (<see cref="Pack"/>/<see cref="Unpack"/>) so the command queue stays
/// allocation-free.
/// </summary>
/// <param name="Error">Why the action was refused (<see cref="EnchantError.None"/> when it ran).</param>
/// <param name="LineIndex">The line added, removed or re-rolled.</param>
/// <param name="EnchantId">The line's enchant id.</param>
/// <param name="Rank">The line's rank afterwards (0 after a cleanse).</param>
public readonly record struct EnchantReceipt(EnchantError Error, byte LineIndex, byte EnchantId, byte Rank)
{
    /// <summary>Packs the receipt into 32 bits: error (8), line (8), enchant id (8), rank (8).</summary>
    /// <returns>The packed value.</returns>
    public uint Pack() => (byte)this.Error | ((uint)this.LineIndex << 8) | ((uint)this.EnchantId << 16) | ((uint)this.Rank << 24);

    /// <summary>Unpacks a value made by <see cref="Pack"/>.</summary>
    /// <param name="packed">Packed value.</param>
    /// <returns>The receipt.</returns>
    public static EnchantReceipt Unpack(uint packed) =>
        new((EnchantError)(packed & 0xFF), (byte)((packed >> 8) & 0xFF), (byte)((packed >> 16) & 0xFF), (byte)(packed >> 24));
}
