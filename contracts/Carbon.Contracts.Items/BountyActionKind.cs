// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Items;

/// <summary>
/// Client action on a daily bounty board contract (ADR-077).
/// </summary>
public enum BountyActionKind : byte
{
    /// <summary>No action.</summary>
    None = 0,

    /// <summary>Request the current day's contracts and progress.</summary>
    Query = 1,

    /// <summary>Accept an available contract slot.</summary>
    Accept = 2,

    /// <summary>Claim rewards for a completed contract slot (or deliver materials for delivery contracts).</summary>
    Claim = 3,

    /// <summary>Abandon an active contract slot.</summary>
    Abandon = 4,
}
