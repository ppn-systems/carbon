// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Desktop.Abstractions.World.Bounties;

/// <summary>
/// Read-only snapshot of the daily bounty board contracts for a world day (ADR-077).
/// </summary>
/// <param name="DayNumber">The world day number of the currently cached contracts.</param>
/// <param name="Contracts">The current daily bounty contracts.</param>
public readonly record struct BountyBoardView(int DayNumber, IReadOnlyList<BountyContractView> Contracts)
{
    /// <summary>Gets an empty bounty board snapshot.</summary>
    public static BountyBoardView Empty { get; } = new(0, []);
}
