// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Items;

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

    /// <summary>Gets a value indicating whether the character currently has an accepted or unclaimed completed contract.</summary>
    public bool HasActiveContract
    {
        get
        {
            if (this.Contracts is null)
            {
                return false;
            }

            for (int i = 0; i < this.Contracts.Count; i++)
            {
                if (this.Contracts[i].State is BountySlotState.Accepted or BountySlotState.Completed)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Gets a value indicating whether any contract is ready to claim.</summary>
    public bool HasReadyToClaim
    {
        get
        {
            if (this.Contracts is null)
            {
                return false;
            }

            for (int i = 0; i < this.Contracts.Count; i++)
            {
                if (this.Contracts[i].State == BountySlotState.Completed)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
