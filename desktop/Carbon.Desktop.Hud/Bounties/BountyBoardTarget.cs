// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Bounties;

/// <summary>
/// Interactive hit-test targets inside the daily bounty board modal (ADR-077).
/// </summary>
public enum BountyBoardTarget : byte
{
    /// <summary>No interactive target under the cursor.</summary>
    None = 0,

    /// <summary>The modal close button.</summary>
    Close = 1,

    /// <summary>One of the contract action buttons.</summary>
    Action = 2,
}
