// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.World.Bounties;

namespace Carbon.Desktop.Hud.Bounties;

/// <summary>What the pane shows of the chosen contract.</summary>
internal enum BountyPaneKind : byte
{
    /// <summary>An offer that can be taken.</summary>
    Sealed,

    /// <summary>An offer on a day whose turns are used up.</summary>
    Exhausted,

    /// <summary>An offer while another contract is taken.</summary>
    Locked,

    /// <summary>The contract being hunted.</summary>
    Active,

    /// <summary>The contract that can be handed in.</summary>
    Ready,

    /// <summary>The contract just handed in, seen a moment longer under its seal.</summary>
    Paid,
}

/// <summary>Which of the kinds a contract of the board is.</summary>
internal static class BountyPaneKinds
{
    public static BountyPaneKind Of(in BountyBoardView board, BountyContractView contract) => contract.State switch
    {
        BountySlotState.Accepted => BountyPaneKind.Active,
        BountySlotState.Completed => BountyPaneKind.Ready,
        BountySlotState.Available or _ => board.HasActiveContract ? BountyPaneKind.Locked
            : board.RemainingDailyTurns <= 0 ? BountyPaneKind.Exhausted
            : BountyPaneKind.Sealed,
    };
}
