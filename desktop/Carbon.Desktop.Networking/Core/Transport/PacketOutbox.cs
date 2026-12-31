// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.DataFrames;
using Nalix.Codec.Pooling;
using Nalix.SDK.Transport;

namespace Carbon.Desktop.Networking.Core.Transport;

/// <summary>Where a feature session sends from: the connection of a character that is in the world, and the one way to send on it.</summary>
/// <param name="connection">Gets the TCP session, or <see langword="null"/> while there is none.</param>
/// <param name="ready">Tells whether the character is in the world.</param>
internal sealed class PacketOutbox(Func<TcpSession?> connection, Func<bool> ready)
{
    private readonly Func<TcpSession?> _connection = connection ?? throw new ArgumentNullException(nameof(connection));
    private readonly Func<bool> _isReady = ready ?? throw new ArgumentNullException(nameof(ready));

    /// <summary>Gets the TCP session while the world session is ready, else <see langword="null"/>.</summary>
    public TcpSession? Ready => _isReady() ? _connection() : null;

    /// <summary>Gets the TCP session whether or not the character is in the world, else <see langword="null"/>.</summary>
    public TcpSession? Current => _connection();

    /// <summary>Gets whether the link is up.</summary>
    public bool IsUp => _connection() is { IsConnected: true };

    /// <summary>Gets whether a request can go: the character is in the world and the link is up.</summary>
    public bool CanSend => _isReady() && this.IsUp;

    /// <summary>
    /// Leases a packet, fills it and sends it. A failure is dropped: a lost connection is handled by the session's own
    /// fault path, and the request is simply not sent.
    /// </summary>
    public static async Task SendAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPacket>(
        TcpSession session, Action<TPacket> populate)
        where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new()
    {
        try
        {
            using PacketScope<TPacket> lease = PacketFactory<TPacket>.Acquire();
            populate(lease.Value);
            await session.SendAsync(lease.Value, session.State.EncryptionEnabled, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
        }
    }
}
