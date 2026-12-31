// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Economy.Storage;

/// <summary>Which bulk move a storage chest is running.</summary>
internal enum ChestBulkKind : byte
{
    /// <summary>None.</summary>
    None = 0,

    /// <summary>Every chest stack to the bag.</summary>
    TakeAll = 1,

    /// <summary>Every backpack stack of an item the chest already holds.</summary>
    StoreMatching = 2,
}
