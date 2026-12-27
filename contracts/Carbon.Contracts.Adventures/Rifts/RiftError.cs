// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Rifts.C2S;

namespace Carbon.Contracts.Adventures.Rifts;

/// <summary>Why a <see cref="RiftCommand"/> was refused.</summary>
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

    /// <summary>A member of a party who does not lead it opens nothing; one in no party may.</summary>
    NotLeader = 4,

    // 5 was NotEnoughMembers, retired by ADR-189 (one person opens a rift too). Never reuse it.

    /// <summary>The tier is above what the lowest member may enter.</summary>
    TierLocked = 6,

    /// <summary>A trade or a duel holds the player's bag.</summary>
    Busy = 7,

    /// <summary>Every rift zone is in use.</summary>
    Full = 8,
}
