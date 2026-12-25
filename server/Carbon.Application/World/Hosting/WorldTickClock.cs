// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Hosting;

/// <summary>The world's tick counter. The tick advances it under the world lock, and everything else reads it.</summary>
internal sealed class WorldTickClock : IWorldClock
{
    /// <inheritdoc/>
    public ulong CurrentTick { get; private set; }

    /// <inheritdoc/>
    public bool IsDrainingCommands { get; private set; }

    public void Advance() => this.CurrentTick++;

    /// <summary>Sets the tick, for the start hour of a debug override.</summary>
    public void WindTo(ulong tick) => this.CurrentTick = tick;

    /// <summary>The queued commands run from here to <see cref="EndDraining"/>.</summary>
    public void BeginDraining() => this.IsDrainingCommands = true;

    public void EndDraining() => this.IsDrainingCommands = false;
}
