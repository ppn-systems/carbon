// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using System;
using System.Threading;

namespace Carbon.Desktop.Networking.Connection;

/// <summary>
/// What state the connection is in, and what is due next. It holds no socket and no task: its callers report what happened, and an event that
/// does not fit changes nothing and returns <see langword="false"/>. Any thread calls it; one lock guards every change, and reads take none.
/// </summary>
internal sealed class ConnectionState
{
    private static readonly TimeSpan s_firstReconnectWait = TimeSpan.FromSeconds(1);
    private readonly Lock _lock = new();
    private readonly RetryWaits _reconnects;
    private volatile ConnectionPhase _phase;

    /// <summary>Initializes an offline state whose waits are deadlines on <paramref name="time"/>.</summary>
    public ConnectionState(TimeProvider time)
    {
        _reconnects = new(time, TimeSpan.FromSeconds(1.5), TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(8));
        this.Datagrams = new(time, _lock);
    }

    /// <summary>Gets the state of the TCP side.</summary>
    public ConnectionPhase Phase => _phase;

    /// <summary>Gets the UDP side.</summary>
    public DatagramSchedule Datagrams { get; }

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

            this.Datagrams.Reset();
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
    public bool EnteredWorld() => this.EnterWorld(static phase => phase is ConnectionPhase.SignedIn or ConnectionPhase.InWorld);

    /// <summary>The hero was taken out of the world and the account stays signed in: nothing is reconnected to one.</summary>
    public bool LeftWorld()
    {
        lock (_lock)
        {
            if (_phase != ConnectionPhase.InWorld)
            {
                return false;
            }

            this.Datagrams.Reset();
            _phase = ConnectionPhase.SignedIn;
            return true;
        }
    }

    /// <summary>The running reconnect brought the hero back into the world.</summary>
    public bool Rejoined() => this.EnterWorld(static phase => phase == ConnectionPhase.Reconnecting);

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

    /// <summary>Gets why the server dismissed this session; meaningful in <see cref="ConnectionPhase.Dismissed"/>.</summary>
    public SessionLinkState DismissedAs { get; private set; } = SessionLinkState.PlayedElsewhere;

    /// <summary>
    /// The server ended this session for good: the hero went to a newer connection, or the owner of a local world shut it
    /// or sent the player out. The first reason stands.
    /// </summary>
    public bool Dismiss(SessionLinkState reason)
    {
        lock (_lock)
        {
            if (_phase is ConnectionPhase.ShutDown or ConnectionPhase.Dismissed)
            {
                return false;
            }

            this.DismissedAs = reason;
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
        lock (_lock)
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
        lock (_lock)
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
    /// The frame's question: are TCP and UDP connected, and is there a character to bring back? A reconnect or a bind it asks for counts as
    /// running until <see cref="ReconnectEnded"/> or <see cref="DatagramSchedule.BindEnded"/>.
    /// </summary>
    public ConnectionDue Due(bool linkUp, bool datagramUp, bool hasHero)
    {
        lock (_lock)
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
        lock (_lock)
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
        lock (_lock)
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
