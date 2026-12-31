// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Bounties;
using Carbon.Desktop.Abstractions.World.Activities.Runs;

namespace Carbon.Desktop.Hud.Activities.Bounties;

/// <summary>
/// The board as this frame reads it: what drawing, a press and the focus all take.
/// </summary>
/// <param name="Board">The board.</param>
/// <param name="Chosen">The slot of the chosen poster.</param>
/// <param name="Contract">What the pane shows: the chosen contract, or the one just handed in; none before the board arrives.</param>
/// <param name="Pane">What the pane says of it.</param>
/// <param name="Button">Its button, or none.</param>
internal readonly record struct BountyPage(
    BountyBoardView Board, int Chosen, BountyContractView? Contract, BountyPaneKind Pane, BountyBoardButton? Button)
{
    public static BountyPage Of(in BountyBoardView board, BountyChoice choice, BountyHandIn handIn)
    {
        if (board.Contracts.Count == 0)
        {
            return new BountyPage(board, 0, null, BountyPaneKind.Sealed, null);
        }

        int chosen = choice.On(in board);
        BountyContractView contract = handIn.Shown ?? board.Contracts[chosen];
        BountyPaneKind pane = handIn.Shown is null ? KindOf(in board, contract) : BountyPaneKind.Paid;
        BountyBoardButton? button = BountyBoardButton.For(pane, board.PendingAbandonSlot == contract.SlotIndex);
        return new BountyPage(board, chosen, contract, pane, button);
    }

    /// <summary>What the pane says of a contract of a board.</summary>
    public static BountyPaneKind KindOf(in BountyBoardView board, BountyContractView contract) => contract.State switch
    {
        BountySlotState.Accepted => BountyPaneKind.Active,
        BountySlotState.Completed => BountyPaneKind.Ready,
        BountySlotState.Available or _ => board.HasActiveContract ? BountyPaneKind.Locked
            : board.RemainingDailyTurns <= 0 ? BountyPaneKind.Exhausted
            : BountyPaneKind.Sealed,
    };

    /// <summary>Whether the creature of the contract is known.</summary>
    public bool Revealed => this.Pane is BountyPaneKind.Active or BountyPaneKind.Ready or BountyPaneKind.Paid;
}
