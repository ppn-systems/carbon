// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.World.Bounties;

/// <summary>
/// Read-only query port for the daily bounty board (ADR-077).
/// </summary>
public interface IWorldBountyView
{
    /// <summary>Gets the latest cached daily bounty board snapshot.</summary>
    BountyBoardView BountyBoard => BountyBoardView.Empty;
}
