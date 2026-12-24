// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;

namespace Carbon.Desktop.Networking.Replication;

/// <summary>The server's simulation time as the client last heard it; written on network threads, read by the frame.</summary>
internal sealed class ServerClock
{
    private double _time;

    /// <summary>Gets or sets the newest server time in seconds.</summary>
    public double Time
    {
        get => Volatile.Read(ref _time);
        set => Volatile.Write(ref _time, value);
    }

    /// <summary>Gets or sets the server's ticks per second.</summary>
    public ushort TickRate { get; set; } = 30;
}
