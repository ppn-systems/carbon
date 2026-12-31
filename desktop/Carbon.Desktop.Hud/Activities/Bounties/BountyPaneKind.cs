// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Activities.Bounties;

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
