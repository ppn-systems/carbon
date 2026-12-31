// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Economy.Storage;

/// <summary>What the pointer is over inside the open storage chest window (ADR-072).</summary>
public enum ChestTarget : byte
{
    /// <summary>Not over any active button or slot.</summary>
    None = 0,

    /// <summary>Window close button.</summary>
    Close = 1,

    /// <summary>One of the 18 storage chest slots (<c>index = 0..17</c>).</summary>
    ChestSlot = 2,

    /// <summary>One of the player's bag slots (<c>index = 0..35</c>).</summary>
    BagSlot = 3,

    /// <summary>The "take all" button.</summary>
    TakeAll = 4,

    /// <summary>The "store what is already here" button.</summary>
    StoreMatching = 5,
}
