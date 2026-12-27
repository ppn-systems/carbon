// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Rifts.C2S;

namespace Carbon.Contracts.Adventures.Rifts;

/// <summary>What a <see cref="RiftCommand"/> asks (ADR-106).</summary>
public enum RiftAction : byte
{
    /// <summary>Own progress and the offer waiting for the player, if any.</summary>
    Query = 0,

    /// <summary>The party leader opens an offer at a tier.</summary>
    Open = 1,

    /// <summary>Agree to the offer.</summary>
    Agree = 2,

    /// <summary>Decline the offer; the leader's decline cancels it.</summary>
    Decline = 3,

    /// <summary>Give up the own place in a running rift.</summary>
    Leave = 4,
}
