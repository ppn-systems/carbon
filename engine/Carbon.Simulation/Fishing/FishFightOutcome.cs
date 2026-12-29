// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Simulation.Fishing;

/// <summary>How a contest stands.</summary>
public enum FishFightOutcome : byte
{
    /// <summary>Nothing is decided.</summary>
    Running = 0,

    /// <summary>The gauge is full.</summary>
    Landed = 1,

    /// <summary>The gauge is empty, or the contest ran its longest.</summary>
    Lost = 2,
}
