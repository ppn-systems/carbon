// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Rifts.S2C;

namespace Carbon.Contracts.Adventures.Rifts;

/// <summary>State shown by a <see cref="RiftChangedEvent"/>.</summary>
public enum RiftPhase : byte
{
    /// <summary>No offer and no run.</summary>
    None = 0,

    /// <summary>An offer waits for the party to agree.</summary>
    Offer = 1,

    /// <summary>A run is being fought.</summary>
    Run = 2,

    /// <summary>The run or the offer just ended; <see cref="RiftEndReason"/> says why.</summary>
    Ended = 3,
}
