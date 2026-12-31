// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.World.Activities.Runs;

/// <summary>Why the server refused the last request on the bounty board.</summary>
public enum BountyRefusal : byte
{
    /// <summary>The last answer refused nothing.</summary>
    None = 0,

    /// <summary>The player stands too far from the board.</summary>
    TooFar = 1,

    /// <summary>The contract or the player is not in a state for it.</summary>
    NotPossible = 2,

    /// <summary>The wallet has no room for the reward's money.</summary>
    NoRoom = 3,
}
