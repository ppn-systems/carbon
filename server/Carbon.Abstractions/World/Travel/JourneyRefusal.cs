// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.World.Travel;

/// <summary>Why a world does not take a journey that an operator may otherwise order (ADR-137).</summary>
public enum JourneyRefusal : byte
{
    /// <summary>No rule of a world refused it.</summary>
    None = 0,

    /// <summary>Only the Tower Keeper leads into the tower (ADR-095).</summary>
    Tower = 1,

    /// <summary>Only the Rift Keeper leads into a rift (ADR-106).</summary>
    Rift = 2,

    /// <summary>Only the guild war leads onto the battlefield and off it (ADR-097).</summary>
    War = 3,
}
