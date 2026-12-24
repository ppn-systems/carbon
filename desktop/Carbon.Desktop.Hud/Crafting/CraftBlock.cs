// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>Why the selected recipe cannot be crafted now.</summary>
internal enum CraftBlock : byte
{
    /// <summary>It can be crafted.</summary>
    None = 0,

    /// <summary>Its station is not in reach.</summary>
    Station = 1,

    /// <summary>The bag lacks ingredients.</summary>
    Materials = 2,

    /// <summary>The wallet lacks the fee.</summary>
    Gold = 3,

    /// <summary>The bag has no room for the output.</summary>
    Room = 4,
}
