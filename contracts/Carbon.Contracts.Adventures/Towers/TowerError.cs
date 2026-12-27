// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Towers.C2S;

namespace Carbon.Contracts.Adventures.Towers;

/// <summary>Why a <see cref="TowerCommand"/> was refused.</summary>
public enum TowerError : byte
{
    /// <summary>Not refused.</summary>
    None = 0,

    /// <summary>The request is malformed or not possible now.</summary>
    InvalidRequest = 1,

    /// <summary>The Tower Keeper is not within reach.</summary>
    OutOfRange = 2,

    /// <summary>Every arena is taken.</summary>
    Full = 3,

    /// <summary>The floor is not an unlocked checkpoint.</summary>
    FloorLocked = 4,

    /// <summary>The milestone floor was never cleared.</summary>
    NotReached = 5,

    /// <summary>The milestone was already paid this week.</summary>
    AlreadyClaimed = 6,

    /// <summary>The backpack has no room for the reward.</summary>
    InventoryFull = 7,

    /// <summary>The wallet cannot hold the reward.</summary>
    WalletCapReached = 8,

    /// <summary>The server could not read or write the tower progress; nothing changed.</summary>
    Unavailable = 9,

    /// <summary>A trade is open.</summary>
    BagFrozen = 10,
}
