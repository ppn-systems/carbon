// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Chat;

namespace Carbon.Abstractions.World;

/// <summary>
/// Decoupled composed transport sink used by <c>Carbon.Application</c> to dispatch AoI entity updates, map edits,
/// combat events, owning-player state, commerce syncs, and chat lines and system notices to active connections without referencing Nalix sockets directly.
/// </summary>
public interface IWorldOutboundSink :
    IEntityReplicationSink,
    IWorldMutationSink,
    ICombatEventSink,
    IStatusEffectSink,
    IPlayerStateSink,
    ICommerceOutboundSink,
    IFurnaceOutboundSink,
    IPlayerTradeOutboundSink,
    IChatOutboundSink
{
}
