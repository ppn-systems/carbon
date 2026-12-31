// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Nalix.SDK.Transport;

namespace Carbon.Desktop.Networking.Connection.Transport;

/// <summary>Binds UDP over the signed-in link and reports to the state how that ended. Runs on the pool.</summary>
/// <param name="links">The two links.</param>
/// <param name="state">The connection's state.</param>
internal sealed class DatagramBinder(TransportLinks links, ConnectionState state)
{
    private readonly TransportLinks _links = links ?? throw new ArgumentNullException(nameof(links));
    private readonly ConnectionState _state = state ?? throw new ArgumentNullException(nameof(state));

    /// <summary>Binds after the hero entered the world, without waiting for the frame to ask.</summary>
    public async Task BindNowAsync(TcpSession tcp, CancellationToken ct)
    {
        if (_state.DatagramBinding())
        {
            await this.BindAsync(tcp, ct).ConfigureAwait(false);
        }
    }

    /// <summary>Runs the bind the frame was asked for; a failure waits for the next one.</summary>
    public async Task RebindAsync()
    {
        try
        {
            CancellationToken operations = _links.Tcp.OperationsToken;
            if (_links.Tcp.Session is { IsConnected: true } tcp && _state.IsSignedIn && !operations.IsCancellationRequested)
            {
                await this.BindAsync(tcp, operations).ConfigureAwait(false);
                return;
            }

            _ = _state.Datagrams.BindEnded(bound: false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Torn down while binding; the next interval retries.
        }
    }

    private async Task BindAsync(TcpSession tcp, CancellationToken ct)
    {
        bool bound = false;
        try
        {
            bound = await _links.Udp.BindAsync(tcp, _links.Tcp.Host, ct).ConfigureAwait(false);
        }
        finally
        {
            _ = _state.Datagrams.BindEnded(bound);
        }
    }
}
