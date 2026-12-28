// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Networking.Session;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Connection;

/// <summary>
/// Everything between the client and the server: what the session asks of the connection, each as one whole operation.
/// It knows nothing about the world: packets go to the subscription callbacks. The frame thread calls <see cref="Step"/>
/// and reads; sign-in and sign-out run on the pool; a dismissal comes from the network thread.
/// </summary>
internal sealed class ServerConnection : IAsyncDisposable
{
    private readonly TransportLinks _links;
    private readonly DatagramBinder _datagrams;
    private readonly ConnectionSender _sender;

    /// <summary>Initializes a connection that is not connected.</summary>
    /// <param name="serverPublicKeyHex">Pinned server key, or <see langword="null"/> to trust on first use.</param>
    /// <param name="subscribeTcp">Adds the packet handlers to a fresh TCP session.</param>
    /// <param name="subscribeUdp">Adds the packet handlers to a fresh UDP session.</param>
    /// <param name="notify">Tells the player what a reconnect came to.</param>
    /// <param name="time">The clock the waits and deadlines are on.</param>
    /// <param name="shutdown">Cancelled when the session is over.</param>
    public ServerConnection(
        string? serverPublicKeyHex,
        Action<TcpSession, CompositeSubscription> subscribeTcp,
        Action<DatagramSession, CompositeSubscription> subscribeUdp,
        Action<HudNotice> notify,
        TimeProvider time,
        CancellationToken shutdown)
    {
        ArgumentNullException.ThrowIfNull(time);
        this.State = new ConnectionState(time);
        _links = new TransportLinks(serverPublicKeyHex, subscribeTcp, subscribeUdp, time);
        _datagrams = new DatagramBinder(_links, this.State);
        _sender = new ConnectionSender(_links, this.State, shutdown);
        this.Ping = new PingMeter(new LinkPingTarget(this), time);
        this.Reconnect = new LinkReconnect(_links, this.State, this.SignIn, time, notify, shutdown);
    }

    /// <summary>Gets the state.</summary>
    public ConnectionState State { get; }

    /// <summary>Gets the sign-in a reconnect repeats.</summary>
    public RememberedSignIn SignIn { get; } = new();

    /// <summary>Gets what measures the round trip.</summary>
    public PingMeter Ping { get; }

    /// <summary>Gets the reconnect.</summary>
    public LinkReconnect Reconnect { get; }

    /// <summary>Gets what sends the gameplay packets.</summary>
    public IGameplayPacketTransport Sender => _sender;

    /// <summary>Gets the TCP session, connected or not.</summary>
    public TcpSession? Tcp => _links.Tcp.Session;

    /// <summary>Gets a value indicating whether TCP is connected.</summary>
    public bool IsConnected => _links.Tcp.IsUp;

    /// <summary>Gets a value indicating whether UDP is connected.</summary>
    public bool IsUdpActive => _links.Udp.IsUp;

    /// <summary>Gets a value indicating whether TCP is connected and signed in.</summary>
    public bool IsAuthenticated => this.IsConnected && this.State.IsSignedIn;

    /// <summary>Gets the token of what runs on the current link.</summary>
    public CancellationToken LinkToken => _links.Tcp.OperationsToken;

    /// <summary>
    /// Gets what the player is told about the connection: reconnecting until the hero is back, between two tries and before
    /// the frame has seen the loss too.
    /// </summary>
    public SessionLinkState LinkState => this.State.Phase switch
    {
        ConnectionPhase.Dismissed => this.State.DismissedAs,
        ConnectionPhase.GivenUp => SessionLinkState.SignedOut,
        ConnectionPhase.Lost or ConnectionPhase.Waiting or ConnectionPhase.Reconnecting => SessionLinkState.Reconnecting,
        ConnectionPhase.InWorld when !this.IsConnected => SessionLinkState.Reconnecting,
        ConnectionPhase.Offline or ConnectionPhase.Connecting or ConnectionPhase.Linked or ConnectionPhase.SignedIn
            or ConnectionPhase.InWorld or ConnectionPhase.ShutDown or _ =>
            this.IsConnected ? SessionLinkState.Online : SessionLinkState.Offline,
    };

    /// <summary>
    /// Returns the connected session for <paramref name="host"/>:<paramref name="port"/>, or closes what there is, runs
    /// <paramref name="onNewConnection"/> and opens a fresh one, on which nothing is signed in.
    /// </summary>
    public async Task<TcpSession> OpenAsync(string host, ushort port, Action onNewConnection, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(onNewConnection);
        using GateLease lease = await _links.HoldAsync(ct).ConfigureAwait(false);
        if (_links.Tcp.Reuse(host, port) is { } existing)
        {
            return existing;
        }

        await _links.CloseAsync().ConfigureAwait(false);
        onNewConnection();
        ObjectDisposedException.ThrowIf(!this.State.Connecting(), this);

        bool opened = false;
        try
        {
            TcpSession tcp = await _links.OpenAsync(host, port, ct).ConfigureAwait(false);
            _ = this.State.Linked();
            opened = true;
            return tcp;
        }
        finally
        {
            if (!opened)
            {
                await _links.CloseAsync().ConfigureAwait(false);
                _ = this.State.ConnectFailed();
            }
        }
    }

    /// <summary>Gets the link to ask on as the signed-in account.</summary>
    /// <exception cref="InvalidOperationException">Nothing is connected, or nobody is signed in.</exception>
    public TcpSession RequireSignedInTcp() =>
        this.Tcp is { IsConnected: true } tcp && this.State.IsSignedIn
            ? tcp
            : throw new InvalidOperationException("Session must connect and authenticate before issuing world requests.");

    /// <summary>Closes the link a failed request used, unless a newer one replaced it.</summary>
    public async Task DropAsync(TcpSession used)
    {
        using GateLease lease = await _links.HoldAsync().ConfigureAwait(false);
        if (ReferenceEquals(this.Tcp, used))
        {
            _ = this.State.LinkLost();
            await _links.CloseAsync().ConfigureAwait(false);
        }
    }

    /// <summary>The hero is in the world: binds UDP, and reconnects a loss from now on.</summary>
    public async Task HeroEnteredAsync(TcpSession tcp, CancellationToken ct)
    {
        _ = this.State.EnteredWorld();
        _links.Tcp.HeroInWorld(true);
        await _datagrams.BindNowAsync(tcp, ct).ConfigureAwait(false);
    }

    /// <summary>The hero left the world and the account stays signed in: UDP stops with the world.</summary>
    public async Task HeroLeftAsync(CancellationToken ct)
    {
        using GateLease lease = await _links.HoldAsync(ct).ConfigureAwait(false);
        await _links.Udp.CloseAsync().ConfigureAwait(false);
        _ = this.State.LeftWorld();
        _links.Tcp.HeroInWorld(false);
    }

    /// <summary>
    /// The frame's step while in a world: reports a loss once, and starts the reconnect or the UDP bind that is due.
    /// </summary>
    /// <param name="hasHero">Whether there is a character to bring back.</param>
    /// <param name="onConnectionLost">Clears the replicated view and tells the player.</param>
    /// <param name="reconnect">Runs one reconnect.</param>
    public void Step(bool hasHero, Action onConnectionLost, Func<Task> reconnect)
    {
        ConnectionDue due = this.State.Due(this.IsConnected, this.IsUdpActive, hasHero);
        if ((due & ConnectionDue.ReportLoss) != 0)
        {
            onConnectionLost();
        }

        if ((due & ConnectionDue.Reconnect) != 0)
        {
            _ = this.RunReconnectAsync(reconnect);
        }

        if ((due & ConnectionDue.BindDatagram) != 0)
        {
            _ = _datagrams.RebindAsync();
        }
    }

    /// <summary>
    /// Signs out: forgets the sign-in, stops UDP and the reconnect, tells a connected server, and then runs
    /// <paramref name="leaveWorld"/>. The TCP link stays open.
    /// </summary>
    public async Task SignOutAsync(Action leaveWorld, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(leaveWorld);
        this.SignIn.Forget();
        using GateLease lease = await _links.HoldAsync(ct).ConfigureAwait(false);
        _links.Tcp.CancelOperations();
        await _links.Udp.CloseAsync().ConfigureAwait(false);

        bool signedIn = this.State.IsSignedIn;
        _ = this.State.SignOut();
        _links.Tcp.HeroInWorld(false);
        if (signedIn && this.Tcp is { IsConnected: true } tcp)
        {
            await SignOutRequest.SendAsync(tcp, ct).ConfigureAwait(false);
        }

        leaveWorld();
    }

    /// <summary>
    /// Ends the connection for good: nothing connects afterwards. Closes both links, runs <paramref name="closed"/> while
    /// nothing else can use them, and releases them.
    /// </summary>
    public async Task ShutDownAsync(Action closed)
    {
        ArgumentNullException.ThrowIfNull(closed);
        _ = this.State.ShutDown();
        this.SignIn.Forget();
        using (await _links.HoldAsync().ConfigureAwait(false))
        {
            await _links.CloseAsync().ConfigureAwait(false);
            closed();
        }

        await _links.DisposeAsync().ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        // A connection that was shut down is already released.
        if (this.State.Phase != ConnectionPhase.ShutDown)
        {
            await this.ShutDownAsync(static () => { }).ConfigureAwait(false);
        }
    }

    /// <summary>Sends UDP to another port than the server names, for tests.</summary>
    internal ushort DatagramPortForTesting
    {
        set => _links.Udp.Port = value;
    }

    /// <summary>Gets how many pings the link may miss before it counts as lost.</summary>
    internal int MissesBeforeLoss => _links.Tcp.Misses;

    /// <summary>Cuts UDP as a lost path would, so that tests see it come back.</summary>
    internal async Task CutDatagramForTestingAsync()
    {
        await _links.Udp.CloseAsync().ConfigureAwait(false);
        this.State.Datagrams.Cut(TimeSpan.FromSeconds(1.5));
    }

    /// <summary>Cuts both links and keeps the world, so that tests see the whole way back.</summary>
    internal async Task CutLinksForTestingAsync()
    {
        using GateLease lease = await _links.HoldAsync().ConfigureAwait(false);
        await _links.CloseAsync().ConfigureAwait(false);
        _ = this.State.LinksCut(TimeSpan.FromSeconds(0.5));
    }

    private async Task RunReconnectAsync(Func<Task> reconnect)
    {
        try
        {
            await reconnect().ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // A reconnect reports its own failures; what escapes it waits for the next try.
        }
        finally
        {
            _ = this.State.ReconnectEnded();
        }
    }
}
