// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Enchanting;

/// <summary>
/// What one use of the Enchanting panel does (ADR-052).
/// </summary>
public enum EnchantAction : byte
{
    /// <summary>Add one random line with an Enchanting Scroll and gold.</summary>
    Enchant = 0,

    /// <summary>Remove one chosen line with a Cleansing Scroll (nothing refunded).</summary>
    Cleanse = 1,

    /// <summary>Re-roll the rank of one chosen line with a Reroll Scroll.</summary>
    Reroll = 2,
}
