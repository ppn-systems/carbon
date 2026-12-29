// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Fishing;

/// <summary>The <c>fight</c> block of <c>fishing.json</c> (ADR-208). Lengths are shares of the track.</summary>
public sealed record FishingFightEntry
{
    /// <summary>Gets or sets the share of the gauge a contest starts with.</summary>
    public float GaugeStart { get; set; }

    /// <summary>Gets or sets the seconds of covering the mark that fill an empty gauge.</summary>
    public float FillSeconds { get; set; }

    /// <summary>Gets or sets the seconds off the mark that empty a full gauge.</summary>
    public float DrainSeconds { get; set; }

    /// <summary>Gets or sets the first seconds, in which the gauge does not drain.</summary>
    public float GraceSeconds { get; set; }

    /// <summary>Gets or sets the longest a contest lasts, in seconds.</summary>
    public float LongestSeconds { get; set; }

    /// <summary>Gets or sets the seconds a typical contest lasts, which prices are judged by.</summary>
    public float TypicalSeconds { get; set; }

    /// <summary>Gets or sets the zone's upward acceleration while held, in tracks per second squared.</summary>
    public float Rise { get; set; }

    /// <summary>Gets or sets its downward acceleration when let go, in tracks per second squared.</summary>
    public float Fall { get; set; }

    /// <summary>Gets or sets the fastest the zone moves, in tracks per second.</summary>
    public float TopSpeed { get; set; }

    /// <summary>Gets or sets the share of its speed the zone keeps when it bounces off the bottom.</summary>
    public float Bounce { get; set; }
}
