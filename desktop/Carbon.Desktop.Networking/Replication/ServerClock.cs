// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;

namespace Carbon.Desktop.Networking.Replication;

/// <summary>The server's simulation time as the client last heard it; written on network threads, read by the frame.</summary>
internal sealed class ServerClock
{
    private const double InterpolationDelaySeconds = 0.065;

    private double _time;

    /// <summary>Gets or sets the newest server time in seconds.</summary>
    public double Time
    {
        get => Volatile.Read(ref _time);
        set => Volatile.Write(ref _time, value);
    }

    /// <summary>Gets the time the others are drawn at: a little behind, so there is a newer snapshot to move towards.</summary>
    public double RenderTime => Math.Max(0.0, this.Time - InterpolationDelaySeconds);

    /// <summary>
    /// Takes the time a packet of the running world carries, which never sets the clock back: packets arrive out of
    /// order. The caller holds the world lock. Entering a world sets <see cref="Time"/> instead.
    /// </summary>
    public void Advance(double time) => this.Time = Math.Max(this.Time, time);

    /// <summary>Gets or sets the server's ticks per second.</summary>
    public ushort TickRate { get; set; } = 30;
}
