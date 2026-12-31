// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Desktop.Networking.Connection.Auth;
using Nalix.Abstractions.Networking.Protocols;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Connection.Transport;

/// <summary>
/// The encrypted TCP link: its options, its packet handlers, the connect with its handshake refusal, the time sync, the
/// keep-alive and the teardown. Opening and closing run under the connect gate of <see cref="TransportLinks"/>; any
/// thread reads it.
/// </summary>
/// <param name="serverPublicKeyHex">Pinned server key, or <see langword="null"/> to trust on first use.</param>
/// <param name="subscribe">Adds the packet handlers to a fresh session.</param>
internal sealed class TcpLink(string? serverPublicKeyHex, Action<TcpSession, CompositeSubscription> subscribe) : IDisposable
{
    // A link that has answered nothing for this long while the hero is in a world is lost: a path that dies without a
    // word says so no other way, and the hero is brought back by itself. Long enough for a network that stalls and
    // recovers; the package's ping, answered beside the world's tick, is what asks.
    private const int WorldSilenceMilliseconds = 10_000;

    // How that time is spent: two pings, each sent after a pause and then waited for. Outside a world nothing brings a
    // lost link back, so it is given twice as many.
    private const int WorldMisses = 2;
    private const int MissesElsewhere = 2 * WorldMisses;
    private const int KeepAliveIntervalMilliseconds = 2_000;
    private const int KeepAliveTimeoutMilliseconds = (WorldSilenceMilliseconds / WorldMisses) - KeepAliveIntervalMilliseconds;

    private readonly Action<TcpSession, CompositeSubscription> _subscribe = subscribe ?? throw new ArgumentNullException(nameof(subscribe));
    private CompositeSubscription? _subscriptions;
    private CancellationTokenSource? _operations;
    private volatile TcpSession? _session;
    private ushort _port;

    /// <summary>Gets the session, connected or not.</summary>
    public TcpSession? Session => _session;

    /// <summary>Gets a value indicating whether the session is connected.</summary>
    public bool IsUp => _session is { IsConnected: true };

    /// <summary>Gets the host the session is connected to.</summary>
    public string Host { get; private set; } = string.Empty;

    /// <summary>Gets the token of what runs on the current link, cancelled before it is closed.</summary>
    public CancellationToken OperationsToken => _operations?.Token ?? CancellationToken.None;

    /// <summary>Gets the connected session for <paramref name="host"/>:<paramref name="port"/>, if this link is one.</summary>
    public TcpSession? Reuse(string host, ushort port)
    {
        if (_session is { IsConnected: true } existing &&
            existing.State.EncryptionEnabled &&
            string.Equals(this.Host, host, StringComparison.OrdinalIgnoreCase) &&
            _port == port)
        {
            _operations ??= new CancellationTokenSource();
            return existing;
        }

        return null;
    }

    /// <summary>Opens a session with a full handshake; the link must be closed.</summary>
    /// <remarks>
    /// Never a resumed one: the server goes on from the frame count it had accepted, a new session counts from the start,
    /// and so what it sends passes for a replay and is dropped without an answer, its sign-in first.
    /// </remarks>
    public async Task<TcpSession> OpenAsync(string host, ushort port, CancellationToken ct)
    {
        TcpSession tcp = new(
            new TransportOptions
            {
                Address = host,
                Port = port,
                ServerPublicKey = serverPublicKeyHex ?? string.Empty,
                AllowTofu = string.IsNullOrWhiteSpace(serverPublicKeyHex),
                PersistTofuKey = false,
                EncryptRequestsByDefault = true,
                KeepAliveIntervalMillis = KeepAliveIntervalMilliseconds,
                KeepAliveTimeoutMillis = KeepAliveTimeoutMilliseconds,
                KeepAliveMissThreshold = MissesElsewhere,
                ResumeEnabled = false,
                TimeSyncEnabled = true,
            },
            null);

        CompositeSubscription subscriptions = new();
        _subscriptions = subscriptions;
        _subscribe(tcp, subscriptions);

        _session = tcp;
        await HandshakeRefusal.ConnectAsync(tcp, host, port, ct).ConfigureAwait(false);
        try
        {
            _ = await tcp.SyncTimeAsync(timeoutMs: 2_000, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException and not OperationCanceledException)
        {
            // Best-effort clock sync; session continues even if TimeSync is unavailable or times out.
        }

        this.Host = host;
        _port = port;
        _operations = new CancellationTokenSource();
        return tcp;
    }

    /// <summary>Gets how many pings the session may miss before it counts as lost; 0 with no session.</summary>
    public int Misses => _session?.Options.KeepAliveMissThreshold ?? 0;

    /// <summary>The hero is in a world, or left it: how long a silent link is waited for follows.</summary>
    public void HeroInWorld(bool inWorld)
    {
        if (_session is { } session)
        {
            session.Options.KeepAliveMissThreshold = inWorld ? WorldMisses : MissesElsewhere;
        }
    }

    /// <summary>Releases what <see cref="CloseAsync"/> left; the link is closed first.</summary>
    public void Dispose()
    {
        _operations?.Dispose();
        _subscriptions?.Dispose();
        _session?.Dispose();
    }

    /// <summary>Cancels what runs on the link.</summary>
    public void CancelOperations()
    {
        // Only the gate's holder cancels and replaces the source.
        _operations?.Cancel();
        _operations?.Dispose();
        _operations = null;
    }

    /// <summary>Closes the session.</summary>
    public async Task CloseAsync()
    {
        this.CancelOperations();
        _subscriptions?.Dispose();
        _subscriptions = null;

        TcpSession? session = _session;
        if (session is not null)
        {
            try
            {
                if (session.IsConnected)
                {
                    await session.DisconnectGracefullyAsync(ProtocolReason.NONE).ConfigureAwait(false);
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // Best-effort graceful disconnect.
            }

            await session.DisposeAsync().ConfigureAwait(false);
            _session = null;
        }

        this.Host = string.Empty;
        _port = 0;
    }
}
