// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Maps.Travel;

/// <summary>What became of a journey being prepared (ADR-187 D6).</summary>
public enum JourneyPhase : byte
{
    /// <summary>The traveller stands and prepares.</summary>
    Begun = 0,

    /// <summary>The preparation was broken; nothing was paid.</summary>
    Broken = 1,

    /// <summary>It was never begun.</summary>
    Refused = 2,

    /// <summary>The preparation ended and the journey starts.</summary>
    Departed = 3,
}
