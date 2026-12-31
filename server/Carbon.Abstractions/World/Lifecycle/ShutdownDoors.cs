// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.World.Lifecycle;

/// <summary>
/// Whether the server refuses newcomers because it is about to stop: sign-ins and new tower, rift, war, duel and defence
/// entries. One instance is shared by everything that refuses them.
/// </summary>
public sealed class ShutdownDoors
{
    private volatile bool _isClosed;

    /// <summary>Gets or sets whether the doors are closed.</summary>
    public bool IsClosed
    {
        get => _isClosed;
        set => _isClosed = value;
    }
}
