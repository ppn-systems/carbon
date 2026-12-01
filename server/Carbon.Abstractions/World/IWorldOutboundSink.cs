// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.World;

/// <summary>
/// Decoupled composed transport sink used by <c>Carbon.Application</c> to dispatch AoI entity updates, map edits,
/// combat events, owning-player state, and commerce syncs to active connections without referencing Nalix sockets directly.
/// </summary>
public interface IWorldOutboundSink :
    IEntityReplicationSink,
    IWorldMutationSink,
    ICombatEventSink,
    IStatusEffectSink,
    IPlayerStateSink,
    ICommerceOutboundSink,
    IFurnaceOutboundSink,
    IPlayerTradeOutboundSink
{
}
