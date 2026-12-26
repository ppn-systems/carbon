// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Economy.Bounties;

namespace Carbon.Application.World.Bounties;

/// <summary>One character's board in memory. Read and change it under the lock of <see cref="BountyBoardMemory"/>.</summary>
internal sealed class BountyBoardEntry
{
    public BountyDay Day { get; } = new();

    public bool IsHydrating { get; set; }

    public bool IsWriting { get; set; }

    /// <summary>The world that has the character, or <see langword="null"/>.</summary>
    public object? Holder { get; set; }

    /// <summary>
    /// The world whose save has to write this board together with the pay of a claim, or <see langword="null"/> (ADR-175 D7).
    /// </summary>
    public object? PaidBy { get; set; }

    /// <summary>How many claims this board has paid since it came into memory.</summary>
    public int Claims { get; set; }
}
