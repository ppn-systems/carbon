// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;

namespace Carbon.Desktop.Networking.Connection;

/// <summary>
/// What state the connection is in, and what is due next. It holds no socket and no task: its callers report what
/// happened, and an event that does not fit the state changes nothing and returns <see langword="false"/>. Any thread
/// calls it; one lock guards every change, and reading the state takes none.
/// </summary>
/// <param name="time">The clock the waits are deadlines on.</param>
internal sealed class ConnectionState(TimeProvider time)
{
    private static readonly TimeSpan s_firstReconnectWait = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan s_datagramWait = TimeSpan.FromSeconds(1.5);

    private readonly Lock _lock = new();
    private readonly RetryWaits _reconnects = new(
        time, TimeSpan.FromSeconds(1.5), TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(8));

    private readonly RetryWaits _binds = new(
        time, TimeSpan.FromSeconds(1.5), TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(6), TimeSpan.FromSeconds(8));

    private volatile ConnectionPhase _phase;
    private volatile DatagramPhase _datagram;

    /// <summary>Gets the state of the TCP side.</summary>
    public ConnectionPhase Phase => _phase;

    /// <summary>Gets the state of the UDP side.</summary>
    public DatagramPhase Datagram => _datagram;

    /// <summary>Gets a value indicating whether the account is signed in on the current link.</summary>
    public bool IsSignedIn => _phase is ConnectionPhase.SignedIn or ConnectionPhase.InWorld;

    /// <summary>The player's own sign-in opens a new link: not signed in, and no longer dismissed or given up.</summary>
    public bool Connecting()
    {
        lock (_lock)
        {
            if (_phase == ConnectionPhase.ShutDown)
            {
                return false;
            }

            this.ResetDatagramLocked();
            _phase = ConnectionPhase.Connecting;
            return true;
        }
    }

    /// <summary>A new link is open. It is not signed in, and a reconnect's link leaves the reconnect running.</summary>
    public bool Linked()
    {
        lock (_lock)
        {
            if (_phase == ConnectionPhase.Connecting)
            {
                _phase = ConnectionPhase.Linked;
                return true;
            }

            return _phase == ConnectionPhase.Reconnecting;
        }
    }

    /// <summary>The player's own connect failed.</summary>
    public bool ConnectFailed() => this.Move(ConnectionPhase.Connecting, ConnectionPhase.Offline);

    /// <summary>The server accepted the sign-in on the open link.</summary>
    public bool SignedIn() => this.Move(ConnectionPhase.Linked, ConnectionPhase.SignedIn);

    /// <summary>The hero entered the world: a loss is reconnected from now on, and UDP is due shortly.</summary>
    public bool EnteredWorld() => this.EnterWorld(ConnectionPhase.SignedIn);

    /// <summary>The running reconnect brought the hero back into the world.</summary>
    public bool Rejoined() => this.EnterWorld(ConnectionPhase.Reconnecting);

    /// <summary>The link is gone, seen by the frame or by a failed send.</summary>
    public bool LinkLost()
    {
        lock (_lock)
        {
            return this.LoseLinkLocked();
        }
    }

    /// <summary>The server no longer accepts the remembered sign-in.</summary>
    public bool GiveUp() => this.Move(ConnectionPhase.Reconnecting, ConnectionPhase.GivenUp);

    /// <summary>A reconnect ended, however it ended: the wait for the next one starts.</summary>
    public bool ReconnectEnded()
    {
        lock (_lock)
        {
            if (!_reconnects.IsTrying)
            {
                return false;
            }

            _reconnects.End();
            if (_phase == ConnectionPhase.Reconnecting)
            {
                _phase = ConnectionPhase.Waiting;
            }

            return true;
        }
    }

    /// <summary>The server gave the hero to a newer connection.</summary>
    public bool Dismiss()
    {
        lock (_lock)
        {
            if (_phase is ConnectionPhase.ShutDown or ConnectionPhase.Dismissed)
            {
                return false;
            }

            _phase = ConnectionPhase.Dismissed;
            return true;
        }
    }

    /// <summary>The player signs out. A dismissal and a given-up sign-in stay as they are.</summary>
    public bool SignOut()
    {
        lock (_lock)
        {
            bool linked = _phase is ConnectionPhase.SignedIn or ConnectionPhase.InWorld;
            if (!linked && _phase is not (ConnectionPhase.Lost or ConnectionPhase.Waiting or ConnectionPhase.Reconnecting))
            {
                return false;
            }

            this.ResetDatagramLocked();
            _phase = linked ? ConnectionPhase.Linked : ConnectionPhase.Offline;
            return true;
        }
    }

    /// <summary>The session is over.</summary>
    public bool ShutDown()
    {
        lock (_lock)
        {
            bool first = _phase != ConnectionPhase.ShutDown;
            _phase = ConnectionPhase.ShutDown;
            return first;
        }
    }

    /// <summary>Both links were cut on purpose: nothing to report, and a first reconnect after <paramref name="firstWait"/>.</summary>
    public bool LinksCut(TimeSpan firstWait)
    {
        lock (_lock)
        {
            if (_phase is not (ConnectionPhase.SignedIn or ConnectionPhase.InWorld or ConnectionPhase.Lost or ConnectionPhase.Waiting))
            {
                return false;
            }

            this.ResetDatagramLocked();
            _reconnects.Restart(firstWait);
            _phase = ConnectionPhase.Waiting;
            return true;
        }
    }

    /// <summary>A bind that nothing waited for starts: after the hero entered the world.</summary>
    public bool DatagramBinding()
    {
        lock (_lock)
        {
            if (_phase != ConnectionPhase.InWorld)
            {
                return false;
            }

            _datagram = DatagramPhase.Binding;
            return true;
        }
    }

    /// <summary>The running bind ended.</summary>
    public bool DatagramBindEnded(bool bound)
    {
        lock (_lock)
        {
            _binds.End();
            if (_datagram != DatagramPhase.Binding)
            {
                return false;
            }

            _datagram = bound ? DatagramPhase.Bound : DatagramPhase.Waiting;
            return true;
        }
    }

    /// <summary>A send over UDP failed and dropped the link.</summary>
    public bool DatagramFaulted()
    {
        lock (_lock)
        {
            if (_datagram == DatagramPhase.Binding)
            {
                return false;
            }

            _datagram = DatagramPhase.Waiting;
            _binds.Postpone(s_datagramWait);
            return true;
        }
    }

    /// <summary>UDP was cut on purpose; it is bound again after <paramref name="firstWait"/>.</summary>
    public bool DatagramCut(TimeSpan firstWait)
    {
        lock (_lock)
        {
            _datagram = DatagramPhase.Waiting;
            _binds.Restart(firstWait);
            return true;
        }
    }

    /// <summary>
    /// The frame's question, with what it sees of the sockets. A reconnect or a bind it asks for counts as running until
    /// <see cref="ReconnectEnded"/> or <see cref="DatagramBindEnded"/>.
    /// </summary>
    /// <param name="linkUp">Whether TCP is connected.</param>
    /// <param name="datagramUp">Whether UDP is connected.</param>
    /// <param name="hasHero">Whether there is a character to bring back.</param>
    public ConnectionDue Due(bool linkUp, bool datagramUp, bool hasHero)
    {
        lock (_lock)
        {
            if (_phase == ConnectionPhase.InWorld)
            {
                if (linkUp)
                {
                    return this.DatagramDueLocked(datagramUp);
                }

                _ = this.LoseLinkLocked();
            }

            if (!hasHero)
            {
                return ConnectionDue.None;
            }

            if (_phase == ConnectionPhase.Lost)
            {
                _reconnects.Restart(s_firstReconnectWait);
                _phase = ConnectionPhase.Waiting;
                return ConnectionDue.ReportLoss;
            }

            if (_phase != ConnectionPhase.Waiting || !_reconnects.IsDue)
            {
                return ConnectionDue.None;
            }

            _reconnects.Begin();
            _phase = ConnectionPhase.Reconnecting;
            return ConnectionDue.Reconnect;
        }
    }

    private ConnectionDue DatagramDueLocked(bool datagramUp)
    {
        if (datagramUp)
        {
            _datagram = DatagramPhase.Bound;
            _binds.Restart(TimeSpan.Zero);
            return ConnectionDue.None;
        }

        if (_datagram == DatagramPhase.Bound)
        {
            _datagram = DatagramPhase.Waiting;
        }

        if (_datagram != DatagramPhase.Waiting || !_binds.IsDue)
        {
            return ConnectionDue.None;
        }

        _binds.Begin();
        _datagram = DatagramPhase.Binding;
        return ConnectionDue.BindDatagram;
    }

    private bool EnterWorld(ConnectionPhase from)
    {
        lock (_lock)
        {
            if (_phase != from)
            {
                return false;
            }

            _datagram = DatagramPhase.Waiting;
            _binds.Restart(s_datagramWait);
            _phase = ConnectionPhase.InWorld;
            return true;
        }
    }

    private bool LoseLinkLocked()
    {
        bool inWorld = _phase == ConnectionPhase.InWorld;
        if (!inWorld && _phase is not (ConnectionPhase.Linked or ConnectionPhase.SignedIn))
        {
            return false;
        }

        this.ResetDatagramLocked();
        _phase = inWorld ? ConnectionPhase.Lost : ConnectionPhase.Offline;
        return true;
    }

    private bool Move(ConnectionPhase from, ConnectionPhase to)
    {
        lock (_lock)
        {
            if (_phase != from)
            {
                return false;
            }

            _phase = to;
            return true;
        }
    }

    private void ResetDatagramLocked()
    {
        _datagram = DatagramPhase.Waiting;
        _binds.Restart(TimeSpan.Zero);
    }
}
