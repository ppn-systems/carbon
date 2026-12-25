// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Nalix.Abstractions.Networking.Protocols;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Connection;

/// <summary>
/// The encrypted TCP link: its options, its packet handlers, the connect with its handshake refusal, the time sync, the
/// resume state and the teardown. Opening and closing run under the connect gate of <see cref="TransportLinks"/>; any
/// thread reads it.
/// </summary>
/// <param name="serverPublicKeyHex">Pinned server key, or <see langword="null"/> to trust on first use.</param>
/// <param name="subscribe">Adds the packet handlers to a fresh session.</param>
internal sealed class TcpLink(string? serverPublicKeyHex, Action<TcpSession, CompositeSubscription> subscribe) : IDisposable
{
    private readonly Action<TcpSession, CompositeSubscription> _subscribe = subscribe ?? throw new ArgumentNullException(nameof(subscribe));
    private CompositeSubscription? _subscriptions;
    private SessionState? _resumeState;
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

    /// <summary>Opens a session; the link must be closed, keeping the resume state when <paramref name="allowResume"/>.</summary>
    public async Task<TcpSession> OpenAsync(string host, ushort port, bool allowResume, CancellationToken ct)
    {
        SessionState? sharedState = allowResume && _resumeState is { } savedState && HasResumeState(savedState)
            ? CloneResumeState(savedState)
            : null;
        if (!allowResume)
        {
            _resumeState = null;
        }

        TcpSession tcp = new(
            new TransportOptions
            {
                Address = host,
                Port = port,
                ServerPublicKey = serverPublicKeyHex ?? string.Empty,
                AllowTofu = string.IsNullOrWhiteSpace(serverPublicKeyHex),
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

        CompositeSubscription subscriptions = new();
        _subscriptions = subscriptions;
        _subscribe(tcp, subscriptions);

        _session = tcp;
        await HandshakeRefusal.ConnectAsync(tcp, host, port, ct).ConfigureAwait(false);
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

        this.Host = host;
        _port = port;
        _operations = new CancellationTokenSource();
        return tcp;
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

    /// <summary>Closes the session, keeping what resumes it unless <paramref name="keepResume"/> is false.</summary>
    public async Task CloseAsync(bool keepResume)
    {
        this.CancelOperations();
        _subscriptions?.Dispose();
        _subscriptions = null;

        TcpSession? session = _session;
        if (!keepResume)
        {
            _resumeState = null;
        }
        else if (session is not null && HasResumeState(session.State))
        {
            _resumeState = CloneResumeState(session.State);
        }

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

    private static bool HasResumeState(SessionState state) => state.SessionToken != 0 && !state.Secret.IsZero;

    private static SessionState CloneResumeState(SessionState source) => new()
    {
        SessionToken = source.SessionToken,
        Secret = source.Secret,
    };
}
