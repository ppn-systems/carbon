// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Adventures.Towers;

/// <summary>Why a tower run ended.</summary>
public enum TowerEndReason : byte
{
    /// <summary>The run has not ended.</summary>
    None = 0,

    /// <summary>The last floor was cleared.</summary>
    Completed = 1,

    /// <summary>The climber died.</summary>
    Died = 2,

    /// <summary>The floor timer ran out.</summary>
    TimedOut = 3,

    /// <summary>The climber left.</summary>
    Left = 4,

    /// <summary>The climber was disconnected for too long.</summary>
    Disconnected = 5,
}
