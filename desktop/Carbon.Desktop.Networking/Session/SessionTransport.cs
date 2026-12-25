// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Nalix.Abstractions.Networking.Datagrams;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Networking.Protocols;
using Nalix.Abstractions.Primitives;
using Nalix.Codec.DataFrames;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Session;

/// <summary>
/// The client's transports: the encrypted <see cref="TcpSession"/> and the authenticated UDP
/// <see cref="DatagramSession"/>, their packet subscriptions, session resume, the remembered sign-in, and the
/// reconnect timers. It owns the connect gate (TCP connect, reconnect, sign-in and sign-out run one at a time) and the
/// UDP gate (UDP binding). It knows nothing about the world: packets go to the subscription callbacks, and the session
/// runs the world side of a reconnect.
/// </summary>
internal sealed class SessionTransport : IAsyncDisposable
{
    private readonly string? _serverPublicKeyHex;
    private readonly Action<TcpSession, CompositeSubscription> _subscribeTcp;
    private readonly Action<DatagramSession, CompositeSubscription> _subscribeUdp;
    private readonly Func<bool> _isReady;
    private readonly Func<bool> _isDisposed;
    private readonly CancellationToken _disposeToken;
    private readonly SemaphoreSlim _connectGate = new(1, 1);
    private readonly SemaphoreSlim _udpGate = new(1, 1);
    private CompositeSubscription? _tcpSubscriptions;
    private CompositeSubscription? _udpSubscriptions;
    private SessionState? _resumeState;
    private TcpSession? _tcpSession;
    private DatagramSession? _udpSession;
    private CancellationTokenSource? _sessionCts;
    private float _udpReconnectTimer;
    private int _udpReconnectAttempt;
    private int _udpReconnectInFlight;
    private string _lastUsername = string.Empty;
    private string _lastPassword = string.Empty;
    private Bytes32 _lastToken;
    private volatile bool _autoReconnectEnabled;
    private volatile bool _dismissed;
    private bool _wasTcpConnectedLastFrame;
    private float _tcpReconnectTimer;
    private int _tcpReconnectAttempt;
    private int _tcpReconnectInFlight;
    private string _connectedHost = string.Empty;
    private ushort _connectedPort;

    /// <param name="serverPublicKeyHex">Pinned server key, or <see langword="null"/> to trust on first use.</param>
    /// <param name="subscribeTcp">Adds the packet handlers to a fresh TCP session.</param>
    /// <param name="subscribeUdp">Adds the packet handlers to a fresh UDP session.</param>
    /// <param name="isReady">Whether the session has entered a world.</param>
    /// <param name="isDisposed">Whether the session is disposed.</param>
    /// <param name="disposeToken">Cancelled when the session is disposed.</param>
    public SessionTransport(
        string? serverPublicKeyHex,
        Action<TcpSession, CompositeSubscription> subscribeTcp,
        Action<DatagramSession, CompositeSubscription> subscribeUdp,
        Func<bool> isReady,
        Func<bool> isDisposed,
        CancellationToken disposeToken)
    {
        _serverPublicKeyHex = serverPublicKeyHex;
        _subscribeTcp = subscribeTcp ?? throw new ArgumentNullException(nameof(subscribeTcp));
        _subscribeUdp = subscribeUdp ?? throw new ArgumentNullException(nameof(subscribeUdp));
        _isReady = isReady ?? throw new ArgumentNullException(nameof(isReady));
        _isDisposed = isDisposed ?? throw new ArgumentNullException(nameof(isDisposed));
        _disposeToken = disposeToken;
    }

    /// <summary>Gets the TCP session, connected or not.</summary>
    public TcpSession? Tcp => _tcpSession;

    /// <summary>Gets a value indicating whether TCP is connected.</summary>
    public bool IsConnected => _tcpSession is { IsConnected: true };

    /// <summary>Gets a value indicating whether UDP is connected.</summary>
    public bool IsUdpActive => _udpSession is { IsConnected: true };

    /// <summary>Gets or sets a value indicating whether the account signed in on the current TCP session.</summary>
    public bool IsSignedIn { get; set; }

    /// <summary>Gets a value indicating whether TCP is connected and signed in.</summary>
    public bool IsAuthenticated => this.IsConnected && this.IsSignedIn;

    /// <summary>Gets a value indicating whether a full background reconnect is running.</summary>
    public bool IsTcpReconnectInFlight => Volatile.Read(ref _tcpReconnectInFlight) != 0;

    /// <summary>Gets a value indicating whether a lost TCP connection is reconnected in the background.</summary>
    public bool IsAutoReconnectEnabled => _autoReconnectEnabled && !_dismissed;

    /// <summary>
    /// Gets a value indicating whether the server gave the hero to a newer connection (ADR-138). It holds until a sign-in
    /// of the player opens a fresh connection: nothing else brings the reconnect back.
    /// </summary>
    public bool IsDismissed => _dismissed;

    /// <summary>Gets the token of the current transport session, cancelled on teardown.</summary>
    public CancellationToken SessionToken => _sessionCts?.Token ?? CancellationToken.None;

    /// <summary>Gets the host of the last successful sign-in.</summary>
    public string ReconnectHost { get; private set; } = string.Empty;

    /// <summary>Gets the port of the last successful sign-in.</summary>
    public ushort ReconnectPort { get; private set; }

    /// <summary>Gets the user name of the last typed sign-in.</summary>
    public string LastUsername => _lastUsername;

    /// <summary>Gets the password of the last typed sign-in, kept in memory for reconnects.</summary>
    public string LastPassword => _lastPassword;

    /// <summary>Gets the remember-me token of the last token sign-in.</summary>
    public Bytes32 LastToken => _lastToken;

    /// <summary>Waits for the connect gate.</summary>
    public Task AcquireConnectGateAsync(CancellationToken ct = default) => _connectGate.WaitAsync(ct);

    /// <summary>Releases the connect gate.</summary>
    public void ReleaseConnectGate() => _ = _connectGate.Release();

    /// <summary>Remembers a typed sign-in for reconnects.</summary>
    public void RememberPasswordSignIn(string host, ushort port, string username, string password)
    {
        this.ReconnectHost = host;
        this.ReconnectPort = port;
        _lastUsername = username;
        _lastPassword = password;
        Bytes32.Wipe(ref _lastToken);
    }

    /// <summary>Remembers a remember-me token sign-in for reconnects.</summary>
    public void RememberTokenSignIn(string host, ushort port, Bytes32 token)
    {
        this.ReconnectHost = host;
        this.ReconnectPort = port;
        _lastUsername = string.Empty;
        _lastPassword = string.Empty;
        _lastToken = token;
    }

    /// <summary>Records that the server gave the hero to a newer connection.</summary>
    public void Dismiss() => _dismissed = true;

    /// <summary>Stops background reconnects.</summary>
    public void DisableAutoReconnect() => _autoReconnectEnabled = false;

    /// <summary>Forgets the remembered sign-in.</summary>
    public void ForgetCredentials()
    {
        _lastUsername = string.Empty;
        _lastPassword = string.Empty;
        Bytes32.Wipe(ref _lastToken);
    }

    /// <summary>Arms background reconnects after entering a world.</summary>
    public void OnEnteredWorld()
    {
        _autoReconnectEnabled = true;
        _wasTcpConnectedLastFrame = true;
        _tcpReconnectAttempt = 0;
        _tcpReconnectTimer = 0f;
    }

    /// <summary>Restarts the UDP backoff with a first try after <paramref name="delaySeconds"/>.</summary>
    public void ScheduleUdpReconnect(float delaySeconds)
    {
        _udpReconnectAttempt = 0;
        _udpReconnectTimer = delaySeconds;
    }

    /// <summary>Treats TCP as lost and restarts the TCP backoff with a first try after <paramref name="delaySeconds"/>.</summary>
    public void ScheduleTcpReconnect(float delaySeconds)
    {
        _wasTcpConnectedLastFrame = false;
        _tcpReconnectAttempt = 0;
        _tcpReconnectTimer = delaySeconds;
    }

    /// <summary>Records a finished full reconnect.</summary>
    public void MarkTcpRestored()
    {
        _tcpReconnectAttempt = 0;
        _tcpReconnectTimer = 0f;
        _wasTcpConnectedLastFrame = true;
    }

    /// <summary>Stops the reconnect timers and the UDP transport before a sign-out; the caller holds the connect gate.</summary>
    public async Task StopForLogoutLockedAsync()
    {
        _wasTcpConnectedLastFrame = false;
        _tcpReconnectAttempt = 0;
        _tcpReconnectTimer = 0f;
        this.CancelSessionOperations();
        await this.TearDownUdpAsync().ConfigureAwait(false);
        _udpReconnectAttempt = 0;
        _udpReconnectTimer = 0f;
    }

    /// <summary>
    /// Returns the connected TCP session for <paramref name="host"/>:<paramref name="tcpPort"/>, or tears everything
    /// down, runs <paramref name="onNewConnection"/> and opens a fresh one.
    /// </summary>
    public async Task<TcpSession> EnsureTcpConnectedAsync(string host, ushort tcpPort, Action onNewConnection, CancellationToken ct)
    {
        await _connectGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (_tcpSession is { IsConnected: true } existing &&
                existing.State.EncryptionEnabled &&
                string.Equals(_connectedHost, host, StringComparison.OrdinalIgnoreCase) &&
                _connectedPort == tcpPort)
            {
                _sessionCts ??= new CancellationTokenSource();
                return existing;
            }

            await this.TearDownTransportsAsync().ConfigureAwait(false);
            onNewConnection();
            _dismissed = false;
            this.IsSignedIn = false;

            return await this.OpenFreshTcpTransportLockedAsync(host, tcpPort, ct).ConfigureAwait(false);
        }
        finally
        {
            _ = _connectGate.Release();
        }
    }

    /// <summary>Opens a fresh TCP session; the caller holds the connect gate.</summary>
    public async Task<TcpSession> OpenFreshTcpTransportLockedAsync(
        string host,
        ushort tcpPort,
        CancellationToken ct,
        bool allowResume = false)
    {
        await this.TearDownTransportsAsync(clearResumeState: !allowResume).ConfigureAwait(false);

        SessionState? sharedState = allowResume && _resumeState is { } savedState && HasResumeState(savedState)
            ? CloneResumeState(savedState)
            : null;
        if (!allowResume)
        {
            _resumeState = null;
        }

        bool hasPinnedKey = !string.IsNullOrWhiteSpace(_serverPublicKeyHex);
        TcpSession tcp = new(
            new TransportOptions
            {
                Address = host,
                Port = tcpPort,
                ServerPublicKey = _serverPublicKeyHex ?? string.Empty,
                AllowTofu = !hasPinnedKey,
                PersistTofuKey = false,
                EncryptRequestsByDefault = true,
                KeepAliveIntervalMillis = 15_000,
                KeepAliveTimeoutMillis = 5_000,
                KeepAliveMissThreshold = 3,
                ResumeEnabled = true,
                ResumeTimeoutMillis = 3_000,
                ResumeFallbackToHandshake = true,
                TimeSyncEnabled = true,
            },
            sharedState);

        CompositeSubscription tcpSubs = new();
        _tcpSubscriptions = tcpSubs;
        _subscribeTcp(tcp, tcpSubs);

        _tcpSession = tcp;
        await HandshakeRefusal.ConnectAsync(tcp, host, tcpPort, ct).ConfigureAwait(false);
        if (HasResumeState(tcp.State))
        {
            _resumeState = CloneResumeState(tcp.State);
        }

        try
        {
            _ = await tcp.SyncTimeAsync(timeoutMs: 2_000, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException and not OperationCanceledException)
        {
            // Best-effort clock sync; session continues even if TimeSync is unavailable or times out.
        }

        _connectedHost = host;
        _connectedPort = tcpPort;
        _sessionCts = new CancellationTokenSource();
        return tcp;
    }

    /// <summary>Binds authenticated UDP over <paramref name="tcp"/>; a failure leaves the session on TCP only.</summary>
    public async Task TryOpenAuthenticatedUdpAsync(TcpSession tcp, CancellationToken ct)
    {
        await _udpGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await this.TearDownUdpLockedAsync().ConfigureAwait(false);
            if (ct.IsCancellationRequested || !tcp.IsConnected || !tcp.State.EncryptionEnabled)
            {
                return;
            }

            DatagramSession udp = new(tcp);
            try
            {
                CompositeSubscription udpSubs = new();
                _udpSubscriptions = udpSubs;
                _subscribeUdp(udp, udpSubs);

                using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeoutCts.CancelAfter(3000);
                await udp.ConnectAsync(_connectedHost, null, timeoutCts.Token).ConfigureAwait(false);
                _udpSession = udp;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                await this.TearDownUdpLockedAsync().ConfigureAwait(false);
                await udp.DisposeAsync().ConfigureAwait(false);
                throw;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                await this.TearDownUdpLockedAsync().ConfigureAwait(false);
                await udp.DisposeAsync().ConfigureAwait(false);
            }
        }
        finally
        {
            _ = _udpGate.Release();
        }
    }

    /// <summary>
    /// Runs the reconnect timers once per frame while in a world: rebinds UDP with backoff while TCP is up, and after a
    /// TCP loss calls <paramref name="onConnectionLost"/> once, then starts <paramref name="fullReconnect"/> with backoff.
    /// </summary>
    /// <param name="frameDt">Frame time in seconds.</param>
    /// <param name="hasActiveCharacter">Whether a character is in the world (nothing to rejoin otherwise).</param>
    /// <param name="onConnectionLost">Clears the replicated view and tells the player.</param>
    /// <param name="fullReconnect">Reconnects, signs in and rejoins; it handles its own errors.</param>
    public void MonitorHealth(float frameDt, bool hasActiveCharacter, Action onConnectionLost, Func<Task> fullReconnect)
    {
        if (_tcpSession is { IsConnected: true } tcp && this.IsAuthenticated)
        {
            _wasTcpConnectedLastFrame = true;
            _tcpReconnectAttempt = 0;
            _tcpReconnectTimer = 0f;

            if (this.IsUdpActive)
            {
                _udpReconnectAttempt = 0;
                _udpReconnectTimer = 0f;
                return;
            }

            if (Volatile.Read(ref _udpReconnectInFlight) != 0)
            {
                return;
            }

            _udpReconnectTimer -= frameDt;
            if (_udpReconnectTimer > 0f)
            {
                return;
            }

            int udpAttempt = _udpReconnectAttempt;
            float nextUdpBackoff = udpAttempt switch
            {
                0 => 1.5f,
                1 => 3.0f,
                2 => 6.0f,
                _ => 8.0f,
            };
            _udpReconnectAttempt = Math.Min(udpAttempt + 1, 8);
            _udpReconnectTimer = nextUdpBackoff;

            if (Interlocked.CompareExchange(ref _udpReconnectInFlight, 1, 0) == 0)
            {
                _ = this.ReconnectUdpBackgroundAsync(tcp);
            }

            return;
        }

        if (!this.IsAutoReconnectEnabled || !hasActiveCharacter)
        {
            return;
        }

        if (_wasTcpConnectedLastFrame)
        {
            _wasTcpConnectedLastFrame = false;
            onConnectionLost();
            _tcpReconnectAttempt = 0;
            _tcpReconnectTimer = 1.0f;
        }

        if (Volatile.Read(ref _tcpReconnectInFlight) != 0)
        {
            return;
        }

        _tcpReconnectTimer -= frameDt;
        if (_tcpReconnectTimer > 0f)
        {
            return;
        }

        int attempt = _tcpReconnectAttempt;
        float nextBackoff = attempt switch
        {
            0 => 1.5f,
            1 => 3.0f,
            2 => 5.0f,
            _ => 8.0f,
        };
        _tcpReconnectAttempt = Math.Min(attempt + 1, 8);
        _tcpReconnectTimer = nextBackoff;

        if (Interlocked.CompareExchange(ref _tcpReconnectInFlight, 1, 0) == 0)
        {
            _ = RunFullReconnectAsync(fullReconnect);
        }

        async Task RunFullReconnectAsync(Func<Task> reconnect)
        {
            try
            {
                await reconnect().ConfigureAwait(false);
            }
            finally
            {
                _ = Interlocked.Exchange(ref _tcpReconnectInFlight, 0);
            }
        }
    }

    /// <summary>Tears down both transports, keeping the resume state when <paramref name="clearResumeState"/> is false.</summary>
    public async Task TearDownTransportsAsync(bool clearResumeState = true)
    {
        this.CancelSessionOperations();
        await this.TearDownUdpAsync().ConfigureAwait(false);
        _udpReconnectAttempt = 0;
        _udpReconnectTimer = 0f;

        _tcpSubscriptions?.Dispose();
        _tcpSubscriptions = null;

        if (clearResumeState)
        {
            _resumeState = null;
        }
        else if (_tcpSession is { } existingTcp && HasResumeState(existingTcp.State))
        {
            _resumeState = CloneResumeState(existingTcp.State);
        }

        if (_tcpSession is not null)
        {
            try
            {
                if (_tcpSession.IsConnected)
                {
                    await _tcpSession.DisconnectGracefullyAsync(ProtocolReason.NONE).ConfigureAwait(false);
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // Best-effort graceful disconnect.
            }

            await _tcpSession.DisposeAsync().ConfigureAwait(false);
            _tcpSession = null;
        }

        _connectedHost = string.Empty;
        _connectedPort = 0;
    }

    /// <summary>Tears down only the UDP transport.</summary>
    public async Task TearDownUdpAsync()
    {
        await _udpGate.WaitAsync().ConfigureAwait(false);
        try
        {
            await this.TearDownUdpLockedAsync().ConfigureAwait(false);
        }
        finally
        {
            _ = _udpGate.Release();
        }
    }

    /// <summary>Sends over UDP when bound, else (or when UDP fails) over TCP.</summary>
    public async ValueTask SendGameplayPacketAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPacket>(
        TPacket packet,
        DeliveryMethod deliveryMethod,
        byte channel)
        where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new()
    {
        DatagramSession? udp = _udpSession;
        if (udp is { IsConnected: true })
        {
            try
            {
                await udp.SendAsync(packet, deliveryMethod, channel, CancellationToken.None).ConfigureAwait(false);
                return;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _ = this.HandleUdpFaultAsync(udp);
            }
        }

        await this.SendTcpPacketAsync(packet).ConfigureAwait(false);
    }

    /// <summary>Sends over TCP; a failed send tears the transports down for the reconnect loop.</summary>
    public async ValueTask SendTcpPacketAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPacket>(TPacket packet)
        where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new()
    {
        TcpSession? tcp = _tcpSession;
        if (tcp is null || !tcp.IsConnected)
        {
            return;
        }

        try
        {
            await tcp.SendAsync(packet, tcp.State.EncryptionEnabled, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _ = this.HandleTcpFaultAsync(tcp);
        }
    }

    /// <summary>
    /// Releases the gates; the session tears the transports down first, under the connect gate. Waits once on the UDP
    /// gate so any in-flight UDP fault handler exits first.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        await _udpGate.WaitAsync().ConfigureAwait(false);
        _ = _udpGate.Release();

        // Already released by the teardown; disposing again is a no-op.
        _udpSubscriptions?.Dispose();
        _tcpSubscriptions?.Dispose();
        if (_udpSession is not null)
        {
            await _udpSession.DisposeAsync().ConfigureAwait(false);
        }

        if (_tcpSession is not null)
        {
            await _tcpSession.DisposeAsync().ConfigureAwait(false);
        }

        _sessionCts?.Dispose();
        _sessionCts = null;
        _connectGate.Dispose();
        _udpGate.Dispose();
    }

    private static bool HasResumeState(SessionState state) => state.SessionToken != 0 && !state.Secret.IsZero;

    private static SessionState CloneResumeState(SessionState source) => new()
    {
        SessionToken = source.SessionToken,
        Secret = source.Secret,
    };

    private async Task HandleTcpFaultAsync(TcpSession faultedTcp)
    {
        try
        {
            if (_isDisposed())
            {
                return;
            }

            await _connectGate.WaitAsync(_disposeToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException)
        {
            return;
        }

        try
        {
            if (!_isDisposed() && ReferenceEquals(_tcpSession, faultedTcp))
            {
                this.IsSignedIn = false;
                await this.TearDownTransportsAsync(clearResumeState: false).ConfigureAwait(false);
            }
        }
        finally
        {
            _ = _connectGate.Release();
        }
    }

    private async Task ReconnectUdpBackgroundAsync(TcpSession tcp)
    {
        try
        {
            if (_isDisposed())
            {
                return;
            }

            CancellationToken sessionToken = this.SessionToken;
            if (sessionToken.IsCancellationRequested || !_isReady() || !this.IsAuthenticated || !tcp.IsConnected)
            {
                return;
            }

            await this.TryOpenAuthenticatedUdpAsync(tcp, sessionToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException)
        {
            // Session torn down or disposed during UDP reconnect.
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Next interval on MonitorHealth will retry with backoff.
        }
        finally
        {
            _ = Interlocked.Exchange(ref _udpReconnectInFlight, 0);
        }
    }

    private async Task HandleUdpFaultAsync(DatagramSession faultedUdp)
    {
        try
        {
            if (_isDisposed())
            {
                return;
            }

            await _udpGate.WaitAsync(_disposeToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException)
        {
            return;
        }

        try
        {
            if (!_isDisposed() && ReferenceEquals(_udpSession, faultedUdp))
            {
                await this.TearDownUdpLockedAsync().ConfigureAwait(false);
                if (_udpReconnectTimer <= 0f)
                {
                    _udpReconnectTimer = 1.5f;
                }
            }
        }
        finally
        {
            _ = _udpGate.Release();
        }
    }

    private void CancelSessionOperations()
    {
        CancellationTokenSource? cts = Interlocked.Exchange(ref _sessionCts, null);
        if (cts is not null)
        {
            try
            {
                cts.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // Already disposed.
            }

            cts.Dispose();
        }
    }

    private async Task TearDownUdpLockedAsync()
    {
        _udpSubscriptions?.Dispose();
        _udpSubscriptions = null;

        if (_udpSession is not null)
        {
            try
            {
                if (_udpSession.IsConnected)
                {
                    await _udpSession.DisconnectAsync().ConfigureAwait(false);
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // Best-effort datagram teardown.
            }

            await _udpSession.DisposeAsync().ConfigureAwait(false);
            _udpSession = null;
        }
    }
}
