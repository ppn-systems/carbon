// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Items;

/// <summary>State of the own tower run in a <see cref="S2C.TowerStatus"/>.</summary>
public enum TowerPhase : byte
{
    /// <summary>No run.</summary>
    None = 0,

    /// <summary>A floor is being fought against its timer.</summary>
    Fighting = 1,

    /// <summary>Resting before the next floor.</summary>
    Break = 2,

    /// <summary>The run just ended; <see cref="TowerEndReason"/> says why.</summary>
    Ended = 3,
}
