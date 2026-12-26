// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Bounties;

/// <summary>What a kill did to a hero's contracts.</summary>
public enum BountyKill
{
    /// <summary>No contract names what was killed.</summary>
    None = 0,

    /// <summary>A contract counted it.</summary>
    Counted = 1,

    /// <summary>A contract counted it and is now complete.</summary>
    Completed = 2,
}
