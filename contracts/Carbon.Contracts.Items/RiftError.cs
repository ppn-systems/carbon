// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Items;

/// <summary>Why a <see cref="C2S.RiftCommand"/> was refused.</summary>
public enum RiftError : byte
{
    /// <summary>Accepted.</summary>
    None = 0,

    /// <summary>The server has no rift.</summary>
    Unavailable = 1,

    /// <summary>The request makes no sense now.</summary>
    InvalidRequest = 2,

    /// <summary>Too far from the Rift Keeper.</summary>
    OutOfRange = 3,

    /// <summary>Only a party leader opens a rift.</summary>
    NotLeader = 4,

    /// <summary>Fewer than two party members are in Skyhaven.</summary>
    NotEnoughMembers = 5,

    /// <summary>The tier is above what the lowest member may enter.</summary>
    TierLocked = 6,

    /// <summary>A trade or a duel holds the player's bag.</summary>
    Busy = 7,

    /// <summary>Every rift zone is in use.</summary>
    Full = 8,
}
