// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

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

    private readonly RetryWaits _reconnects = new(
        time, TimeSpan.FromSeconds(1.5), TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(8));

    private volatile ConnectionPhase _phase;

    /// <summary>Gets the state of the TCP side.</summary>
    public ConnectionPhase Phase => _phase;

    /// <summary>Gets the UDP side.</summary>
    public DatagramSchedule Datagrams { get; } = new(time);

    /// <summary>Gets a value indicating whether the account is signed in on the current link.</summary>
    public bool IsSignedIn => _phase is ConnectionPhase.SignedIn or ConnectionPhase.InWorld;

    /// <summary>The player's own sign-in opens a new link: not signed in, and no longer dismissed or given up.</summary>
    public bool Connecting()
    {
        lock (this.Datagrams.Guard)
        {
            if (_phase == ConnectionPhase.ShutDown)
            {
                return false;
            }

            this.Datagrams.Reset();
            _phase = ConnectionPhase.Connecting;
            return true;
        }
    }

    /// <summary>A new link is open. It is not signed in, and a reconnect's link leaves the reconnect running.</summary>
    public bool Linked()
    {
        lock (this.Datagrams.Guard)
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
    public bool EnteredWorld() => this.EnterWorld(static phase => phase is ConnectionPhase.SignedIn or ConnectionPhase.InWorld);

    /// <summary>The running reconnect brought the hero back into the world.</summary>
    public bool Rejoined() => this.EnterWorld(static phase => phase == ConnectionPhase.Reconnecting);

    /// <summary>The link is gone, seen by the frame or by a failed send.</summary>
    public bool LinkLost()
    {
        lock (this.Datagrams.Guard)
        {
            return this.LoseLinkLocked();
        }
    }

    /// <summary>The server no longer accepts the remembered sign-in.</summary>
    public bool GiveUp() => this.Move(ConnectionPhase.Reconnecting, ConnectionPhase.GivenUp);

    /// <summary>A reconnect ended, however it ended: the wait for the next one starts.</summary>
    public bool ReconnectEnded()
    {
        lock (this.Datagrams.Guard)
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
    public bool Dismiss() =>
        this.Move(static phase => phase is not (ConnectionPhase.ShutDown or ConnectionPhase.Dismissed), ConnectionPhase.Dismissed);

    /// <summary>The player signs out. A dismissal and a given-up sign-in stay as they are.</summary>
    public bool SignOut()
    {
        lock (this.Datagrams.Guard)
        {
            bool linked = _phase is ConnectionPhase.SignedIn or ConnectionPhase.InWorld;
            if (!linked && _phase is not (ConnectionPhase.Lost or ConnectionPhase.Waiting or ConnectionPhase.Reconnecting))
            {
                return false;
            }

            this.Datagrams.Reset();
            _phase = linked ? ConnectionPhase.Linked : ConnectionPhase.Offline;
            return true;
        }
    }

    /// <summary>The session is over.</summary>
    public bool ShutDown() => this.Move(static phase => phase != ConnectionPhase.ShutDown, ConnectionPhase.ShutDown);

    /// <summary>Both links were cut on purpose: nothing to report, and a first reconnect after <paramref name="firstWait"/>.</summary>
    public bool LinksCut(TimeSpan firstWait)
    {
        lock (this.Datagrams.Guard)
        {
            if (_phase is not (ConnectionPhase.SignedIn or ConnectionPhase.InWorld or ConnectionPhase.Lost or ConnectionPhase.Waiting))
            {
                return false;
            }

            this.Datagrams.Reset();
            _reconnects.Restart(firstWait);
            _phase = ConnectionPhase.Waiting;
            return true;
        }
    }

    /// <summary>A bind that nothing waited for starts: after the hero entered the world.</summary>
    public bool DatagramBinding()
    {
        lock (this.Datagrams.Guard)
        {
            if (_phase != ConnectionPhase.InWorld)
            {
                return false;
            }

            this.Datagrams.Binding();
            return true;
        }
    }

    /// <summary>
    /// The frame's question, with what it sees of the sockets. A reconnect or a bind it asks for counts as running until
    /// <see cref="ReconnectEnded"/> or <see cref="DatagramSchedule.BindEnded"/>.
    /// </summary>
    /// <param name="linkUp">Whether TCP is connected.</param>
    /// <param name="datagramUp">Whether UDP is connected.</param>
    /// <param name="hasHero">Whether there is a character to bring back.</param>
    public ConnectionDue Due(bool linkUp, bool datagramUp, bool hasHero)
    {
        lock (this.Datagrams.Guard)
        {
            if (_phase == ConnectionPhase.InWorld)
            {
                if (linkUp)
                {
                    return this.Datagrams.Due(datagramUp);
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

    private bool EnterWorld(Func<ConnectionPhase, bool> fits)
    {
        lock (this.Datagrams.Guard)
        {
            if (!fits(_phase))
            {
                return false;
            }

            this.Datagrams.EnterWorld();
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

        this.Datagrams.Reset();
        _phase = inWorld ? ConnectionPhase.Lost : ConnectionPhase.Offline;
        return true;
    }

    private bool Move(ConnectionPhase from, ConnectionPhase to) => this.Move(phase => phase == from, to);

    private bool Move(Func<ConnectionPhase, bool> fits, ConnectionPhase to)
    {
        lock (this.Datagrams.Guard)
        {
            if (!fits(_phase))
            {
                return false;
            }

            _phase = to;
            return true;
        }
    }
}
