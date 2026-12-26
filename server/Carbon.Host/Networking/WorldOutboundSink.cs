// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Microsoft.Extensions.Logging;
using Nalix.Framework.Memory.Objects;
using Nalix.Framework.Memory.Pools;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.World.Sinks;
using Carbon.Host.Networking.Columns;

namespace Carbon.Host.Networking;

/// <summary>
/// Pushes world simulation AoI updates and map edits onto live transport connections
/// (routing high-frequency deltas and combat hits over Authenticated UDP when attached, with TCP fallback).
/// </summary>
internal sealed partial class WorldOutboundSink : IEntityReplicationSink, IWorldMutationSink, ICombatEventSink, IStatusEffectSink, IPlayerStateSink, ICommerceOutboundSink,
    IFurnaceOutboundSink, IChestOutboundSink, IPlayerTradeOutboundSink, IDuelOutboundSink, IPetOutboundSink, IGuildWarOutboundSink,
    IWorldBossOutboundSink, IChatOutboundSink, ICommandOutboundSink, IWorldEnvironmentSink, ICodexOutboundSink
{
    private readonly StreamSender _sender;
    private readonly DatagramSender _datagrams;
    private readonly TypedObjectPool<DeltaColumns> _deltaColumns;
    private readonly TypedObjectPool<StatusEffectColumns> _statusEffectColumns;
    private readonly TypedObjectPool<CooldownColumns> _cooldownColumns;
    private readonly TypedObjectPool<TraderStockColumns> _traderStockColumns;

    /// <summary>
    /// Initializes a new instance of the <see cref="WorldOutboundSink"/> class.
    /// </summary>
    /// <param name="sender">The live stream connections.</param>
    /// <param name="datagramLogger">Datagram send failures.</param>
    public WorldOutboundSink(StreamSender sender, ILogger datagramLogger)
    {
        _sender = sender ?? throw new ArgumentNullException(nameof(sender));
        _datagrams = new DatagramSender(datagramLogger, TimeProvider.System);
        _deltaColumns = ObjectPool.Default.CreateTypedPool<DeltaColumns>();
        _statusEffectColumns = ObjectPool.Default.CreateTypedPool<StatusEffectColumns>();
        _cooldownColumns = ObjectPool.Default.CreateTypedPool<CooldownColumns>();
        _traderStockColumns = ObjectPool.Default.CreateTypedPool<TraderStockColumns>();
    }
}
