// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Nalix.Abstractions;
using Nalix.Abstractions.Networking;
using Nalix.Abstractions.Networking.Datagrams;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;
using Nalix.Framework.Injection;
using Nalix.Framework.Memory.Pools;
using Nalix.Network.Connections;
using Nalix.Runtime.Extensions;

namespace Carbon.Host.Networking;

/// <summary>
/// What every outbound sink needs of the live connections: finds the transport of a connection, collects the targets of a
/// send, sends to one and to many, lends the send buffers and reports a failed send.
/// </summary>
internal sealed class StreamSender
{
    private readonly SessionTransportRegistry _transportRegistry;
    private readonly ILogger<StreamSender> _logger;
    private volatile IConnectionHub? _hub;
    private volatile IBufferPoolManager? _bufferPool;

    /// <summary>Initializes a new instance of the <see cref="StreamSender"/> class.</summary>
    /// <param name="transportRegistry">Stream and datagram connections by session.</param>
    /// <param name="logger">Send failures.</param>
    public StreamSender(SessionTransportRegistry transportRegistry, ILogger<StreamSender> logger)
    {
        _transportRegistry = transportRegistry ?? throw new ArgumentNullException(nameof(transportRegistry));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>Finds the stream connection of a session.</summary>
    public bool TryResolveConnection(ulong connectionId, out IConnection? connection)
    {
        IConnectionHub? hub = _hub ?? _transportRegistry.ResolveHub();
        if (hub is null)
        {
            connection = null;
            return false;
        }

        _hub = hub;
        connection = hub.GetConnection(connectionId);
        if (connection is null && _logger.IsEnabled(LogLevel.Debug))
        {
            _logger.LogDebug("TryResolveConnection miss for ConnectionId={ConnectionId}", connectionId);
        }

        return connection is not null;
    }

    /// <summary>Finds the datagram transport of a session that has one.</summary>
    public bool TryResolveDatagram(ulong connectionId, out IDatagramTransport? transport)
    {
        transport = _transportRegistry.TryGetDatagramConnection(connectionId, out DatagramConnection? datagram)
            ? datagram?.Transport as IDatagramTransport
            : null;
        return transport is not null;
    }

    /// <summary>
    /// Collects the connections of <paramref name="recipientConnectionIds"/> into a pooled list, which the caller gives
    /// back with <see cref="Release"/>. Returns <see langword="false"/>, with no list, when none is connected.
    /// </summary>
    public bool TryCollectTargets(ReadOnlySpan<ulong> recipientConnectionIds, out List<IConnection>? targets)
    {
        if (recipientConnectionIds.IsEmpty)
        {
            targets = null;
            return false;
        }

        List<IConnection> collected = ListPool<IConnection>.Instance.Rent(recipientConnectionIds.Length);
        for (int i = 0; i < recipientConnectionIds.Length; i++)
        {
            if (this.TryResolveConnection(recipientConnectionIds[i], out IConnection? conn) && conn is not null)
            {
                collected.Add(conn);
            }
        }

        if (collected.Count == 0)
        {
            Release(collected);
            targets = null;
            return false;
        }

        targets = collected;
        return true;
    }

    /// <summary>Gives a list of targets back to its pool.</summary>
    public static void Release(List<IConnection> targets) => ListPool<IConnection>.Instance.Return(targets);

    /// <summary>Writes a packet to one stream, encrypted when the connection has a cipher. A failed send throws.</summary>
    public static ValueTask WriteAsync<TPacket>(IConnection connection, TPacket packet)
        where TPacket : IPacket =>
        connection.SendAsync(packet, enableEncrypt: connection.Algorithm != CipherSuiteType.None, CancellationToken.None);

    /// <summary>Sends a packet to one stream. A failed send is reported, not thrown.</summary>
    public ValueTask SendAsync<TPacket>(IConnection connection, TPacket packet, string packetName)
        where TPacket : IPacket
    {
        try
        {
            ValueTask send = WriteAsync(connection, packet);
            return send.IsCompletedSuccessfully ? ValueTask.CompletedTask : this.ObserveAsync(send, packetName);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            this.Report(packetName, ex);
            return ValueTask.CompletedTask;
        }
    }

    /// <summary>Sends one packet to every target. A failed send is reported, not thrown.</summary>
    public ValueTask BroadcastAsync<TPacket>(List<IConnection> targets, TPacket packet, string packetName)
        where TPacket : IPacket
    {
        if (targets.Count == 1)
        {
            return this.SendAsync(targets[0], packet, packetName);
        }

        List<Task>? pending = null;
        for (int i = 0; i < targets.Count; i++)
        {
            ValueTask send = this.SendAsync(targets[i], packet, packetName);
            if (!send.IsCompletedSuccessfully)
            {
                pending ??= ListPool<Task>.Instance.Rent(targets.Count - i);
                pending.Add(send.AsTask());
            }
        }

        return pending is null ? ValueTask.CompletedTask : AwaitAllAsync(pending);
    }

    /// <summary>Lets a send run on by itself; a finished one is consumed at once.</summary>
    public static void Forget(ValueTask send)
    {
        if (send.IsCompletedSuccessfully)
        {
            send.GetAwaiter().GetResult();
        }
        else
        {
            _ = send.AsTask();
        }
    }

    /// <summary>Waits for a send that is under way and reports its failure.</summary>
    public async ValueTask ObserveAsync(ValueTask send, string packetName)
    {
        try
        {
            await send.ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            this.Report(packetName, ex);
        }
    }

    /// <summary>Waits for the sends of a pooled list, which goes back to its pool.</summary>
    public static async ValueTask AwaitAllAsync(List<Task> pending)
    {
        try
        {
            await Task.WhenAll(pending).ConfigureAwait(false);
        }
        finally
        {
            ListPool<Task>.Instance.Return(pending, clearItems: true);
        }
    }

    /// <summary>Gets the pool of the send buffers, or <see langword="null"/> before the host has made one.</summary>
    public IBufferPoolManager? ResolveBufferPool() =>
        _bufferPool ??= InstanceManager.Instance.GetExistingInstance<IBufferPoolManager>();

    /// <summary>Lends a buffer of at least <paramref name="length"/> bytes.</summary>
    public static byte[] RentBuffer(IBufferPoolManager? bufferPool, int length) =>
        bufferPool is not null ? bufferPool.Rent(length) : ArrayPool<byte>.Shared.Rent(length);

    /// <summary>Takes a buffer back into the pool that lent it.</summary>
    public static void ReturnBuffer(IBufferPoolManager? bufferPool, byte[] buffer)
    {
        if (bufferPool is not null)
        {
            bufferPool.Return(buffer);
        }
        else
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    /// <summary>Logs a failed send.</summary>
    public void Report(string packetName, Exception ex)
    {
        if (_logger.IsEnabled(LogLevel.Debug))
        {
            _logger.LogDebug(ex, "Outbound push failed for {PacketType}", packetName);
        }
    }
}
