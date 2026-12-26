// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;
using Carbon.Economy.Bounties;

namespace Carbon.Application.World.Bounties;

/// <summary>One character's board in memory. Read and change it under the lock of <see cref="BountyBoardMemory"/>.</summary>
internal sealed class BountyBoardEntry
{
    public BountyDay Day { get; } = new();

    public bool IsHydrating { get; set; }

    public bool IsWriting { get; set; }

    /// <summary>The world that has the character, or <see langword="null"/>.</summary>
    public object? Holder { get; set; }

    /// <summary>
    /// The players of the world whose save has to write this board together with the pay of a claim, or
    /// <see langword="null"/> (ADR-175 D7).
    /// </summary>
    public PlayerRegistry? PaidBy { get; private set; }

    /// <summary>How many claims this board has paid since it came into memory.</summary>
    public int Claims { get; private set; }

    /// <summary>A claim was paid in the world of <paramref name="players"/>, whose save now has to write the board.</summary>
    public void RecordPayment(PlayerRegistry players)
    {
        this.PaidBy = players;
        this.Claims++;
    }

    /// <summary>
    /// The board is saved with its pay, as it was after <paramref name="claims"/> claims. One that has paid again since stays
    /// owed.
    /// </summary>
    public void RecordPaymentSaved(int claims)
    {
        if (this.Claims == claims)
        {
            this.PaidBy = null;
        }
    }
}
