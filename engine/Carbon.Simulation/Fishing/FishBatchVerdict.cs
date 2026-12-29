// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Simulation.Fishing;

/// <summary>What <see cref="FishFightReferee"/> makes of a batch of steps.</summary>
public enum FishBatchVerdict : byte
{
    /// <summary>The steps were taken.</summary>
    Taken = 0,

    /// <summary>They run further ahead of the time passed than is allowed; nothing changed.</summary>
    TooEarly = 1,

    /// <summary>They do not begin where the contest stands; nothing changed.</summary>
    OutOfOrder = 2,
}
