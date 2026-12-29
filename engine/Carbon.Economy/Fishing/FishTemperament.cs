// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Fishing;

/// <summary>How a fish moves in a contest (ADR-208 D6).</summary>
public enum FishTemperament : byte
{
    /// <summary>Short, slow moves with long rests.</summary>
    Calm = 0,

    /// <summary>Stops, then dashes.</summary>
    Darting = 1,

    /// <summary>Plunges fast and climbs slowly, keeping low.</summary>
    Diving = 2,

    /// <summary>Leaps up fast and sinks slowly, keeping high.</summary>
    Rising = 3,

    /// <summary>Long moves with hardly a rest.</summary>
    Wild = 4,
}
