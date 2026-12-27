// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Hosting;
using Carbon.Contracts.Maps.Travel;
using Carbon.Maps.Travel;

namespace Carbon.Application.World.FastTravel;

/// <summary>Times the preparations on the tick (ADR-187 D1).</summary>
internal sealed class JourneyTimer(IWorldClock clock, ushort tickRate, JourneyTimings timings)
{
    /// <summary>Gets how long a journey of the kind is prepared.</summary>
    public uint Milliseconds(JourneyKind kind) => (uint)MathF.Round(this.Seconds(kind) * 1000f);

    /// <summary>Gets the tick a preparation begun now ends at.</summary>
    public ulong EndTick(JourneyKind kind) => clock.CurrentTick + (ulong)MathF.Ceiling(this.Seconds(kind) * tickRate);

    /// <summary>Gets whether the tick has come.</summary>
    public bool IsDue(ulong endTick) => clock.CurrentTick >= endTick;

    private float Seconds(JourneyKind kind) => kind switch
    {
        JourneyKind.Balloon => timings.BalloonSeconds,
        JourneyKind.Recall => timings.RecallSeconds,
        JourneyKind.Waystone or _ => timings.WaystoneSeconds,
    };
}
