// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Connection.Transport;

/// <summary>
/// The authenticated UDP link: bound over a TCP session, and torn down on its own. Its gate lets one bind or teardown run
/// at a time; any thread calls it.
/// </summary>
/// <param name="subscribe">Adds the packet handlers to a fresh session.</param>
/// <param name="time">The clock the bind's deadline is on.</param>
internal sealed class UdpLink(Action<DatagramSession, CompositeSubscription> subscribe, TimeProvider time) : IAsyncDisposable
{
    private static readonly TimeSpan s_bindDeadline = TimeSpan.FromSeconds(3);

    private readonly Action<DatagramSession, CompositeSubscription> _subscribe = subscribe ?? throw new ArgumentNullException(nameof(subscribe));
    private readonly SemaphoreSlim _gate = new(1, 1);
    private CompositeSubscription? _subscriptions;
    private volatile DatagramSession? _session;

    /// <summary>
    /// Gets or sets the port bound to in place of the one the server's ticket names, so that tests can stand between.
    /// </summary>
    public ushort? Port { get; set; }

    /// <summary>Gets the session, connected or not.</summary>
    public DatagramSession? Session => _session;

    /// <summary>Gets a value indicating whether the session is connected.</summary>
    public bool IsUp => _session is { IsConnected: true };

    /// <summary>Binds a fresh session over <paramref name="tcp"/>; a failure leaves the client on TCP only.</summary>
    /// <returns>Whether it is bound.</returns>
    public async Task<bool> BindAsync(TcpSession tcp, string host, CancellationToken ct)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await this.TearDownAsync().ConfigureAwait(false);
            if (ct.IsCancellationRequested || !tcp.IsConnected || !tcp.State.EncryptionEnabled)
            {
                return false;
            }

            DatagramSession udp = new(tcp);
            try
            {
                CompositeSubscription subscriptions = new();
                _subscriptions = subscriptions;
                _subscribe(udp, subscriptions);

                using CancellationTokenSource deadline = new(s_bindDeadline, time);
                using CancellationTokenSource bounded = CancellationTokenSource.CreateLinkedTokenSource(ct, deadline.Token);
                await udp.ConnectAsync(host, this.Port, bounded.Token).ConfigureAwait(false);
                _session = udp;
                return true;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                await this.TearDownAsync().ConfigureAwait(false);
                await udp.DisposeAsync().ConfigureAwait(false);
                ct.ThrowIfCancellationRequested();
                return false;
            }
        }
        finally
        {
            _ = _gate.Release();
        }
    }

    /// <summary>Tears the session down.</summary>
    public async Task CloseAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            await this.TearDownAsync().ConfigureAwait(false);
        }
        finally
        {
            _ = _gate.Release();
        }
    }

    /// <summary>
    /// Tears down <paramref name="faulted"/> if it is still the session, and then tells <paramref name="dropped"/> before
    /// another bind can start. Returns quietly when <paramref name="shutdown"/> is cancelled.
    /// </summary>
    public async Task DropAsync(DatagramSession faulted, Action dropped, CancellationToken shutdown)
    {
        try
        {
            await _gate.WaitAsync(shutdown).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException)
        {
            return;
        }

        try
        {
            if (!shutdown.IsCancellationRequested && ReferenceEquals(_session, faulted))
            {
                await this.TearDownAsync().ConfigureAwait(false);
                dropped();
            }
        }
        finally
        {
            _ = _gate.Release();
        }
    }

    /// <summary>Waits for what runs under the gate, then releases everything.</summary>
    public async ValueTask DisposeAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            await this.DisconnectAsync().ConfigureAwait(false);
            if (_session is not null)
            {
                await _session.DisposeAsync().ConfigureAwait(false);
                _session = null;
            }
        }
        finally
        {
            _ = _gate.Release();
        }

        _gate.Dispose();
    }

    private async Task TearDownAsync()
    {
        await this.DisconnectAsync().ConfigureAwait(false);
        if (_session is { } session)
        {
            await session.DisposeAsync().ConfigureAwait(false);
            _session = null;
        }
    }

    private async Task DisconnectAsync()
    {
        _subscriptions?.Dispose();
        _subscriptions = null;

        if (_session is { } session)
        {
            try
            {
                if (session.IsConnected)
                {
                    await session.DisconnectAsync().ConfigureAwait(false);
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // Best-effort datagram teardown.
            }
        }
    }
}
