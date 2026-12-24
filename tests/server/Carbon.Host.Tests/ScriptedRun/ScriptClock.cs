// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Host.Tests.ScriptedRun;

/// <summary>The only clock of the scripted run: nothing in it waits for real time.</summary>
internal sealed class ScriptClock : TimeProvider
{
    public const int TickRate = 30;

    public DateTimeOffset Now { get; set; } = new(2026, 12, 24, 5, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => this.Now;

    public void Tick() => this.Now += TimeSpan.FromTicks(TimeSpan.TicksPerSecond / TickRate);
}
