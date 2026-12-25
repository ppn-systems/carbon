// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;

namespace Carbon.Desktop.Networking.Connection;

/// <summary>
/// The UDP side of the connection's state: whether it is bound, and when the next bind is due. It belongs to a
/// <see cref="ConnectionState"/>, which takes the same lock, so any thread calls it.
/// </summary>
/// <param name="time">The clock the waits are deadlines on.</param>
internal sealed class DatagramSchedule(TimeProvider time)
{
    private static readonly TimeSpan s_firstWait = TimeSpan.FromSeconds(1.5);

    private readonly RetryWaits _binds = new(
        time, TimeSpan.FromSeconds(1.5), TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(6), TimeSpan.FromSeconds(8));

    private volatile DatagramPhase _phase;

    /// <summary>Gets the one lock of the connection's state: it guards both sides.</summary>
    public Lock Guard { get; } = new();

    /// <summary>Gets the state; any thread reads it.</summary>
    public DatagramPhase Phase => _phase;

    /// <summary>The link under it is gone: nothing is bound and no wait is left.</summary>
    public void Reset() => this.Cut(TimeSpan.Zero);

    /// <summary>The hero entered the world: a bind is due shortly.</summary>
    public void EnterWorld() => this.Cut(s_firstWait);

    /// <summary>Not bound any more; bound again after <paramref name="firstWait"/>.</summary>
    public bool Cut(TimeSpan firstWait)
    {
        lock (this.Guard)
        {
            _phase = DatagramPhase.Waiting;
            _binds.Restart(firstWait);
            return true;
        }
    }

    /// <summary>A bind that nothing waited for starts.</summary>
    public void Binding()
    {
        lock (this.Guard)
        {
            _phase = DatagramPhase.Binding;
        }
    }

    /// <summary>The running bind ended.</summary>
    public bool BindEnded(bool bound)
    {
        lock (this.Guard)
        {
            _binds.End();
            if (_phase != DatagramPhase.Binding)
            {
                return false;
            }

            _phase = bound ? DatagramPhase.Bound : DatagramPhase.Waiting;
            return true;
        }
    }

    /// <summary>A failed send dropped the link; a running bind replaces it anyway.</summary>
    public bool Faulted()
    {
        lock (this.Guard)
        {
            if (_phase == DatagramPhase.Binding)
            {
                return false;
            }

            _phase = DatagramPhase.Waiting;
            _binds.Postpone(s_firstWait);
            return true;
        }
    }

    /// <summary>The frame's question over a signed-in link: a lost bind is due at once, and each failure waits longer.</summary>
    public ConnectionDue Due(bool datagramUp)
    {
        lock (this.Guard)
        {
            if (datagramUp)
            {
                _phase = DatagramPhase.Bound;
                _binds.Restart(TimeSpan.Zero);
                return ConnectionDue.None;
            }

            if (_phase == DatagramPhase.Bound)
            {
                _phase = DatagramPhase.Waiting;
            }

            if (_phase != DatagramPhase.Waiting || !_binds.IsDue)
            {
                return ConnectionDue.None;
            }

            _binds.Begin();
            _phase = DatagramPhase.Binding;
            return ConnectionDue.BindDatagram;
        }
    }
}
