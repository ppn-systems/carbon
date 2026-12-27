// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Adventures.Defence;

/// <summary>Where a base defence battle stands, or why the war horn did not start one (ADR-096).</summary>
public enum DefencePhase : byte
{
    /// <summary>Not a phase.</summary>
    None = 0,

    /// <summary>The battle runs.</summary>
    Active = 1,

    /// <summary>The post stood through the last wave.</summary>
    Won = 2,

    /// <summary>The guard post fell.</summary>
    PostFallen = 3,

    /// <summary>No entitled player stayed near.</summary>
    Abandoned = 4,

    /// <summary>A restart cancelled the battle and the war horn came back.</summary>
    Cancelled = 5,

    /// <summary>Refused: the player has no building rights on the plot.</summary>
    NoRights = 6,

    /// <summary>Refused: no guard post is near.</summary>
    NoPost = 7,

    /// <summary>Refused: villages, Skyhaven and caverns hold no battles.</summary>
    Forbidden = 8,

    /// <summary>Refused: the plot fought less than two hours ago.</summary>
    Cooldown = 9,

    /// <summary>Refused: the plot is already under attack.</summary>
    Busy = 10,

    /// <summary>Refused: the world already runs as many battles as it can.</summary>
    WorldFull = 11,

    /// <summary>Refused: the guard post tile still owes a war horn from a cancelled battle.</summary>
    HornOwed = 12,

    /// <summary>Refused: the bag is held by a trade, a duel or a save.</summary>
    BagLocked = 13,
}
