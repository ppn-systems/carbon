// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Towers.S2C;

namespace Carbon.Contracts.Adventures.Towers;

/// <summary>State of the own tower run in a <see cref="TowerChangedEvent"/>.</summary>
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
