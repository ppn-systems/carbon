// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Adventures.Treasure;

/// <summary>What happened to the owner's treasure hunt (ADR-088).</summary>
public enum TreasureEvent : byte
{
    /// <summary>No event.</summary>
    None = 0,

    /// <summary>A map was used and the hiding place is being chosen.</summary>
    Searching = 1,

    /// <summary>A hunt is running; the circle is set.</summary>
    Circle = 2,

    /// <summary>A dig started.</summary>
    Digging = 3,

    /// <summary>The dig was broken off.</summary>
    DigCancelled = 4,

    /// <summary>The dig found nothing: the treasure is far.</summary>
    Far = 5,

    /// <summary>The dig found nothing: the treasure is near.</summary>
    Near = 6,

    /// <summary>The dig found nothing: the treasure is very near.</summary>
    VeryNear = 7,

    /// <summary>The dig hit and guards rose.</summary>
    Guarded = 8,

    /// <summary>The guards vanished; the hunt goes on.</summary>
    GuardsGone = 9,

    /// <summary>The treasure lies on the ground; the hunt is over.</summary>
    Found = 10,

    /// <summary>The hunt was given up.</summary>
    Abandoned = 11,

    /// <summary>No hiding place was found; the map stays in the bag.</summary>
    NoSite = 12,
}
