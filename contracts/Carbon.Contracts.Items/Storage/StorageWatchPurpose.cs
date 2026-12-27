// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Items.Storage;

/// <summary>Which window wants the totals of the chests in reach (ADR-123).</summary>
public enum StorageWatchPurpose : byte
{
    /// <summary>No window: stop sending.</summary>
    None = 0,

    /// <summary>The crafting window: Storeroom chests are measured from the nearest station.</summary>
    Crafting = 1,

    /// <summary>The build palette: Storeroom chests are measured from the player.</summary>
    Building = 2,
}
