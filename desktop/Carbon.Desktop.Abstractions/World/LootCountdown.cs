// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Abstractions.World;

/// <summary>Counts down the time dropped loot stays on the ground (ADR-122 D1), from the moment the client heard of it.</summary>
/// <param name="Clock">The clock that measures it.</param>
/// <param name="Started">The clock's timestamp when it started.</param>
/// <param name="Seconds">The lifetime.</param>
public sealed record LootCountdown(TimeProvider Clock, long Started, int Seconds)
{
    /// <summary>Gets the whole seconds left, rounded up; 0 once the loot is gone.</summary>
    public int SecondsLeft => Math.Max(0, (int)Math.Ceiling(this.Seconds - this.Clock.GetElapsedTime(this.Started).TotalSeconds));
}
