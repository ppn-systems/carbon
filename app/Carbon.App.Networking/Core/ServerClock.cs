// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;

namespace Carbon.App.Networking.Core;

/// <summary>The server's simulation time as the client last heard it; written on network threads, read by the frame.</summary>
internal sealed class ServerClock(TimeProvider? time = null)
{
    private const double InterpolationDelaySeconds = 0.065;

    // A link that stalls, or a held world, must not run the clock on.
    private const double MostSinceHeardSeconds = 0.5;

    private readonly TimeProvider _local = time ?? TimeProvider.System;
    private double _time;
    private long _heard;

    /// <summary>Gets or sets the newest server time in seconds.</summary>
    public double Time
    {
        get => Volatile.Read(ref _time);
        set
        {
            Volatile.Write(ref _time, value);
            Volatile.Write(ref _heard, _local.GetTimestamp());
        }
    }

    /// <summary>Gets the server's time now: the newest heard, and what has passed here since, up to a limit.</summary>
    public double Now => this.Time + Math.Min(_local.GetElapsedTime(Volatile.Read(ref _heard)).TotalSeconds, MostSinceHeardSeconds);

    /// <summary>Gets the time the others are drawn at: a little behind, so there is a newer snapshot to move towards.</summary>
    public double RenderTime => Math.Max(0.0, this.Time - InterpolationDelaySeconds);

    /// <summary>
    /// Takes the time a packet of the running world carries, which never sets the clock back: packets arrive out of
    /// order. The caller holds the world lock. Entering a world sets <see cref="Time"/> instead.
    /// </summary>
    public void Advance(double time)
    {
        if (time > this.Time)
        {
            this.Time = time;
        }
    }

    /// <summary>Gets or sets the server's ticks per second.</summary>
    public ushort TickRate { get; set; } = 30;
}
