// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Hosting;

/// <summary>Reads where the world's tick stands.</summary>
internal interface IWorldClock
{
    /// <summary>Gets the tick being simulated.</summary>
    ulong CurrentTick { get; }

    /// <summary>Gets whether the tick is running its queued commands, so output is staged and not sent at once.</summary>
    bool IsDrainingCommands { get; }
}
