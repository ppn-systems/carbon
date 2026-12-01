// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Enchanting;

/// <summary>
/// The dominant enchant category of an item (prompt #19): the category holding the most lines, or
/// <see cref="Mixed"/> when two or more categories tie. Clients colour the item's enchant aura by it.
/// </summary>
public enum EnchantAuraKind : byte
{
    /// <summary>No enchant lines.</summary>
    None = 0,

    /// <summary>Mostly offense lines.</summary>
    Offense = 1,

    /// <summary>Mostly defense lines.</summary>
    Defense = 2,

    /// <summary>Mostly utility lines.</summary>
    Utility = 3,

    /// <summary>No single category leads.</summary>
    Mixed = 4,
}
