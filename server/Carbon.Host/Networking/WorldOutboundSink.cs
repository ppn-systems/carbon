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
using Nalix.Framework.Memory.Objects;
using Nalix.Framework.Memory.Pools;
using Nalix.Runtime.Extensions;
using Carbon.Abstractions.World.Sinks;
using Carbon.Host.Networking.Columns;

namespace Carbon.Host.Networking;

/// <summary>
/// Pushes world simulation AoI updates and map edits onto live transport connections
/// (routing high-frequency deltas and combat hits over Authenticated UDP when attached, with TCP fallback).
/// </summary>
internal sealed partial class WorldOutboundSink : IWorldOutboundSink
{
    private readonly SessionTransportRegistry _transportRegistry;
    private readonly ILogger<WorldOutboundSink> _logger;
    private readonly TypedObjectPool<DeltaColumns> _deltaColumns;
    private readonly TypedObjectPool<StatusEffectColumns> _statusEffectColumns;
    private readonly TypedObjectPool<CooldownColumns> _cooldownColumns;
    private readonly TypedObjectPool<TraderStockColumns> _traderStockColumns;
    private volatile IConnectionHub? _hub;
    private volatile IBufferPoolManager? _bufferPool;

    /// <summary>
    /// Initializes a new instance of the <see cref="WorldOutboundSink"/> class.
    /// </summary>
    /// <param name="transportRegistry">Stream and datagram connections by session.</param>
    /// <param name="logger">Send failures.</param>
    public WorldOutboundSink(SessionTransportRegistry transportRegistry, ILogger<WorldOutboundSink> logger)
    {
        _transportRegistry = transportRegistry ?? throw new ArgumentNullException(nameof(transportRegistry));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _deltaColumns = ObjectPool.Default.CreateTypedPool<DeltaColumns>();
        _statusEffectColumns = ObjectPool.Default.CreateTypedPool<StatusEffectColumns>();
        _cooldownColumns = ObjectPool.Default.CreateTypedPool<CooldownColumns>();
        _traderStockColumns = ObjectPool.Default.CreateTypedPool<TraderStockColumns>();
    }

    /// <summary>Binds the live connection hub created by the host builder.</summary>
    public void AttachHub(IConnectionHub hub) =>
        _hub = hub ?? throw new ArgumentNullException(nameof(hub));

    private bool TryResolveConnection(ulong connectionId, out IConnection? connection)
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

    private bool TryCollectStreamTargets(ReadOnlySpan<ulong> recipientConnectionIds, out List<IConnection>? targets)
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
            ListPool<IConnection>.Instance.Return(collected);
            targets = null;
            return false;
        }

        targets = collected;
        return true;
    }

    private static ValueTask BroadcastToTargetsAsync<TPacket>(
        List<IConnection> targets,
        TPacket packet,
        string packetName,
        ILogger logger)
        where TPacket : IPacket
    {
        if (targets.Count == 1)
        {
            return SendSingleStreamAsync(targets[0], packet, packetName, logger);
        }

        List<Task>? pending = null;
        for (int i = 0; i < targets.Count; i++)
        {
            ValueTask vt = SendSingleStreamAsync(targets[i], packet, packetName, logger);
            if (!vt.IsCompletedSuccessfully)
            {
                pending ??= ListPool<Task>.Instance.Rent(targets.Count - i);
                pending.Add(vt.AsTask());
            }
        }

        return pending is null ? ValueTask.CompletedTask : AwaitPendingAsync(pending);
    }

    private static async ValueTask AwaitPendingAsync(List<Task> pending)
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

    private static ValueTask SendSingleStreamAsync<TPacket>(
        IConnection connection,
        TPacket packet,
        string packetName,
        ILogger logger)
        where TPacket : IPacket
    {
        try
        {
            ValueTask vt = SendStreamAsync(connection, packet);
            if (vt.IsCompletedSuccessfully)
            {
                return ValueTask.CompletedTask;
            }

            return AwaitStreamWithLogAsync(vt, packetName, logger);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, packetName, ex);
            return ValueTask.CompletedTask;
        }
    }

    private static async ValueTask AwaitStreamWithLogAsync(
        ValueTask sendTask,
        string packetName,
        ILogger logger)
    {
        try
        {
            await sendTask.ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, packetName, ex);
        }
    }

    private IBufferPoolManager? ResolveBufferPool() =>
        _bufferPool ??= InstanceManager.Instance.GetExistingInstance<IBufferPoolManager>();

    private static byte[] RentBuffer(IBufferPoolManager? bufferPool, int length) =>
        bufferPool is not null ? bufferPool.Rent(length) : ArrayPool<byte>.Shared.Rent(length);

    private static void ReturnBuffer(IBufferPoolManager? bufferPool, byte[] buffer)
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

    private static async ValueTask SendSerializedDatagramAsync(
        IDatagramTransport transport,
        IPacket packet,
        DeliveryMethod method,
        byte channel,
        IBufferPoolManager? bufferPool)
    {
        int length = packet.Length;
        byte[] buffer = RentBuffer(bufferPool, length);
        try
        {
            int written = packet.Serialize(buffer.AsSpan(0, length));
            await transport.SendAsync(buffer.AsMemory(0, written), method, channel, CancellationToken.None).ConfigureAwait(false);
        }
        finally
        {
            ReturnBuffer(bufferPool, buffer);
        }
    }

    private static ValueTask SendStreamAsync<TPacket>(IConnection connection, TPacket packet)
        where TPacket : IPacket =>
        connection.SendAsync(packet, enableEncrypt: connection.Algorithm != CipherSuiteType.None, CancellationToken.None);

    private static void LogSendFailure(ILogger logger, string packetName, Exception ex)
    {
        if (logger.IsEnabled(LogLevel.Debug))
        {
            logger.LogDebug(ex, "Outbound push failed for {PacketType}", packetName);
        }
    }
}
