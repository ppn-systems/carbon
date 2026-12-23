// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Commands;

namespace Carbon.Abstractions.World.Sinks;

/// <summary>
/// Decoupled composed transport sink used by <c>Carbon.Application</c> to dispatch AoI entity updates, map edits,
/// combat events, owning-player state, commerce syncs, chat lines, system notices, command feedback, and world
/// environment snapshots to active connections without referencing Nalix sockets directly.
/// </summary>
public interface IWorldOutboundSink :
    IEntityReplicationSink,
    IWorldMutationSink,
    ICombatEventSink,
    IStatusEffectSink,
    IPlayerStateSink,
    ICommerceOutboundSink,
    IFurnaceOutboundSink,
    IChestOutboundSink,
    IPlayerTradeOutboundSink,
    IDuelOutboundSink,
    IPetOutboundSink,
    IGuildWarOutboundSink,
    IWorldBossOutboundSink,
    IChatOutboundSink,
    ICommandOutboundSink,
    IWorldEnvironmentSink,
    ICodexOutboundSink
{
}
