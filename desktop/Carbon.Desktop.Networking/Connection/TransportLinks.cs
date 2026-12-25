// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Connection;

/// <summary>
/// The two links and the connect gate: a connect, a reconnect, a sign-out and every teardown of the TCP link hold it, so
/// they run one at a time. Any thread calls it.
/// </summary>
/// <param name="serverPublicKeyHex">Pinned server key, or <see langword="null"/> to trust on first use.</param>
/// <param name="subscribeTcp">Adds the packet handlers to a fresh TCP session.</param>
/// <param name="subscribeUdp">Adds the packet handlers to a fresh UDP session.</param>
/// <param name="time">The clock the UDP bind's deadline is on.</param>
internal sealed class TransportLinks(
    string? serverPublicKeyHex,
    Action<TcpSession, CompositeSubscription> subscribeTcp,
    Action<DatagramSession, CompositeSubscription> subscribeUdp,
    TimeProvider time) : IAsyncDisposable
{
    private readonly SemaphoreSlim _connectGate = new(1, 1);

    public TcpLink Tcp { get; } = new(serverPublicKeyHex, subscribeTcp);

    public UdpLink Udp { get; } = new(subscribeUdp, time);

    /// <summary>Takes the connect gate.</summary>
    public async Task<GateLease> HoldAsync(CancellationToken ct = default)
    {
        await _connectGate.WaitAsync(ct).ConfigureAwait(false);
        return new GateLease(_connectGate);
    }

    /// <summary>Closes both links and opens a fresh TCP one. Call it holding the gate.</summary>
    public async Task<TcpSession> OpenAsync(string host, ushort port, bool allowResume, CancellationToken ct)
    {
        await this.CloseAsync(keepResume: allowResume).ConfigureAwait(false);
        return await this.Tcp.OpenAsync(host, port, allowResume, ct).ConfigureAwait(false);
    }

    /// <summary>Closes both links. Call it holding the gate.</summary>
    public async Task CloseAsync(bool keepResume = false)
    {
        this.Tcp.CancelOperations();
        await this.Udp.CloseAsync().ConfigureAwait(false);
        await this.Tcp.CloseAsync(keepResume).ConfigureAwait(false);
    }

    /// <summary>Releases the gates; both links are closed first.</summary>
    public async ValueTask DisposeAsync()
    {
        using (await this.HoldAsync().ConfigureAwait(false))
        {
            await this.CloseAsync().ConfigureAwait(false);
        }

        await this.Udp.DisposeAsync().ConfigureAwait(false);
        this.Tcp.Dispose();
        _connectGate.Dispose();
    }
}
