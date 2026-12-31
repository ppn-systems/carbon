// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Adventures.Bounties;

namespace Carbon.Desktop.Abstractions.World.Activities.Runs;

/// <summary>
/// Read-only snapshot of the daily bounty board contracts and daily turn counter (ADR-077).
/// </summary>
/// <param name="DayNumber">The world day number of the currently cached contracts.</param>
/// <param name="Contracts">The current daily bounty contracts.</param>
/// <param name="DailyTurnsUsed">Number of daily bounty turns already consumed today.</param>
/// <param name="MaxDailyTurns">Maximum number of daily bounty turns allowed per day.</param>
/// <param name="PendingAbandonSlot">The slot the player is asked to confirm abandoning, else <see langword="null"/>.</param>
/// <param name="Refusal">Why the last answer refused its request.</param>
public readonly record struct BountyBoardView(
    int DayNumber,
    IReadOnlyList<BountyContractView> Contracts,
    byte DailyTurnsUsed = 0,
    byte MaxDailyTurns = BountyTierCatalog.MaxDailyTurns,
    byte? PendingAbandonSlot = null,
    BountyRefusal Refusal = BountyRefusal.None)
{
    /// <summary>Gets an empty bounty board snapshot.</summary>
    public static BountyBoardView Empty { get; } = new(0, []);

    /// <summary>Gets the effective daily turn cap.</summary>
    public int EffectiveMaxTurns => this.MaxDailyTurns > 0 ? this.MaxDailyTurns : BountyTierCatalog.MaxDailyTurns;

    /// <summary>Gets the remaining daily bounty turns available today.</summary>
    public int RemainingDailyTurns => System.Math.Max(0, this.EffectiveMaxTurns - this.DailyTurnsUsed);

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
