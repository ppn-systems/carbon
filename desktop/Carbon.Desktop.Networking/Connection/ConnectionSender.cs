// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Desktop.Networking.Connection.Auth;
using Carbon.Desktop.Networking.Connection.Transport;
using Carbon.Desktop.Networking.Core;
using Nalix.Abstractions.Networking.Datagrams;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.DataFrames;
using Nalix.SDK.Transport;

namespace Carbon.Desktop.Networking.Connection;

/// <summary>
/// Sends over UDP while it is bound, else (or when UDP fails) over TCP. A failed send is a fault of that link only: it
/// drops the link if it is still the current one. The frame thread starts sends; a fault is handled on the pool.
/// </summary>
/// <param name="links">The two links.</param>
/// <param name="state">The connection's state.</param>
/// <param name="shutdown">Cancelled when the session is over.</param>
internal sealed class ConnectionSender(TransportLinks links, ConnectionState state, CancellationToken shutdown) : IGameplayPacketTransport
{
    private readonly TransportLinks _links = links ?? throw new ArgumentNullException(nameof(links));
    private readonly ConnectionState _state = state ?? throw new ArgumentNullException(nameof(state));
    private readonly Action _datagramDropped = () => state.Datagrams.Faulted();

    /// <inheritdoc/>
    public async ValueTask SendGameplayAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPacket>(
        TPacket packet,
        DeliveryMethod deliveryMethod,
        byte channel)
        where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new()
    {
        DatagramSession? udp = _links.Udp.Session;
        if (udp is { IsConnected: true })
        {
            try
            {
                await udp.SendAsync(packet, deliveryMethod, channel, CancellationToken.None).ConfigureAwait(false);
                return;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _ = _links.Udp.DropAsync(udp, _datagramDropped, shutdown);
            }
        }

        await this.SendTcpAsync(packet).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async ValueTask SendTcpAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPacket>(TPacket packet)
        where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new()
    {
        TcpSession? tcp = _links.Tcp.Session;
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
            _ = this.DropTcpAsync(tcp);
        }
    }

    /// <summary>
    /// Takes a failed TCP send: closes <paramref name="faulted"/>, unless a newer link replaced it.
    /// </summary>
    public async Task DropTcpAsync(TcpSession faulted)
    {
        GateLease lease;
        try
        {
            if (shutdown.IsCancellationRequested)
            {
                return;
            }

            lease = await _links.HoldAsync(shutdown).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException)
        {
            return;
        }

        using (lease)
        {
            if (!shutdown.IsCancellationRequested && ReferenceEquals(_links.Tcp.Session, faulted))
            {
                _ = _state.LinkLost();
                await _links.CloseAsync().ConfigureAwait(false);
            }
        }
    }
}
