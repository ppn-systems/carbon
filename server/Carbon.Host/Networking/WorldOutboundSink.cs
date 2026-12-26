// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Microsoft.Extensions.Logging;
using Nalix.Framework.Memory.Objects;
using Nalix.Framework.Memory.Pools;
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
    private readonly StreamSender _sender;
    private readonly DatagramSender _datagrams;
    private readonly TypedObjectPool<DeltaColumns> _deltaColumns;
    private readonly TypedObjectPool<StatusEffectColumns> _statusEffectColumns;
    private readonly TypedObjectPool<CooldownColumns> _cooldownColumns;
    private readonly TypedObjectPool<TraderStockColumns> _traderStockColumns;

    /// <summary>
    /// Initializes a new instance of the <see cref="WorldOutboundSink"/> class.
    /// </summary>
    /// <param name="transportRegistry">Stream and datagram connections by session.</param>
    /// <param name="sender">The live stream connections.</param>
    /// <param name="logger">Datagram send failures.</param>
    public WorldOutboundSink(SessionTransportRegistry transportRegistry, StreamSender sender, ILogger<WorldOutboundSink> logger)
    {
        _transportRegistry = transportRegistry ?? throw new ArgumentNullException(nameof(transportRegistry));
        _sender = sender ?? throw new ArgumentNullException(nameof(sender));
        _datagrams = new DatagramSender(logger, TimeProvider.System);
        _deltaColumns = ObjectPool.Default.CreateTypedPool<DeltaColumns>();
        _statusEffectColumns = ObjectPool.Default.CreateTypedPool<StatusEffectColumns>();
        _cooldownColumns = ObjectPool.Default.CreateTypedPool<CooldownColumns>();
        _traderStockColumns = ObjectPool.Default.CreateTypedPool<TraderStockColumns>();
    }
}
