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
}
