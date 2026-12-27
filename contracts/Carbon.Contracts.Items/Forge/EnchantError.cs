// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Items.Forge;

/// <summary>
/// Why the server refused an Enchanting panel action (ADR-052); nothing was spent. The client maps each value to a
/// localized message. Wire values are stable: append new members, never renumber.
/// </summary>
public enum EnchantError : byte
{
    /// <summary>The action ran.</summary>
    None = 0,

    /// <summary>The slot, scroll or line index is not valid.</summary>
    InvalidRequest = 1,

    /// <summary>The slot holds another item than the client named (it moved before the request ran).</summary>
    ItemMismatch = 2,

    /// <summary>The item cannot be enchanted (not a weapon, armor piece, accessory or tool).</summary>
    NotEnchantable = 3,

    /// <summary>The scroll's grade does not reach the item's tier.</summary>
    ScrollTooWeak = 4,

    /// <summary>The item already holds as many lines as it may.</summary>
    LineCapReached = 5,

    /// <summary>No enchant can still be added without a duplicate, a conflict or a budget overflow.</summary>
    PoolExhausted = 6,

    /// <summary>The bag holds no such scroll.</summary>
    MissingScroll = 7,

    /// <summary>The wallet cannot pay the gold fee.</summary>
    NotEnoughGold = 8,

    /// <summary>No forge is in reach.</summary>
    OutOfRange = 9,

    /// <summary>The chosen line does not exist on the item.</summary>
    NoSuchLine = 10,
}
