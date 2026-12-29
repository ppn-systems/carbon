// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;

namespace Carbon.Application.World.Hosting;

/// <summary>The world's tick counter. The tick advances it under the world lock, and everything else reads it.</summary>
internal sealed class WorldTickClock : IWorldClock
{
    /// <inheritdoc/>
    public ulong CurrentTick { get; private set; }

    public void Advance() => this.CurrentTick++;

    /// <summary>Sets the tick, for a test that needs a clock standing at a given one. A running host only advances it.</summary>
    public void WindTo(ulong tick) => this.CurrentTick = tick;
}
