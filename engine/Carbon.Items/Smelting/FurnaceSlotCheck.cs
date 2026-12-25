// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Smelting;

/// <summary>Whether a furnace slot takes a move, and if not why (ADR-053).</summary>
public enum FurnaceSlotCheck : byte
{
    /// <summary>The move goes through.</summary>
    Ok = 0,

    /// <summary>The input takes only what the furnace can smelt.</summary>
    NotSmeltable = 1,

    /// <summary>The fuel slot takes only fuel.</summary>
    NotFuel = 2,

    /// <summary>Nothing is put into the output.</summary>
    OutputOnly = 3,

    /// <summary>The slot holds another item.</summary>
    OtherItem = 4,

    /// <summary>The slot holds a full stack of the item.</summary>
    Full = 5,

    /// <summary>The bag has no room for the item taken out.</summary>
    BagFull = 6,
}
