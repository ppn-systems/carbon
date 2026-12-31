// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Activities.Bounties;

/// <summary>What a press on the bounty board is on.</summary>
public enum BountyBoardTarget : byte
{
    /// <summary>Nothing that answers a press.</summary>
    None = 0,

    /// <summary>The close button.</summary>
    Close = 1,

    /// <summary>A poster on the wall.</summary>
    Poster = 2,

    /// <summary>The chosen contract's button.</summary>
    Button = 3,
}
