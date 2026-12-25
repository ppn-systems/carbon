// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Smelting;

/// <summary>Whether a furnace slot has room for one more item of a kind (ADR-053).</summary>
public enum FurnaceFit : byte
{
    /// <summary>The slot is empty, or holds the same item with room left.</summary>
    Fits = 0,

    /// <summary>The slot holds another item.</summary>
    Taken = 1,

    /// <summary>The slot holds a full stack of the item.</summary>
    Full = 2,
}
