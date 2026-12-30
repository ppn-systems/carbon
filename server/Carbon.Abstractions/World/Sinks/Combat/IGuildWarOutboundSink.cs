// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Snapshots.Combat;

namespace Carbon.Abstractions.World.Sinks.Combat;

/// <summary>Guild war packets (ADR-097).</summary>
public interface IGuildWarOutboundSink
{
    /// <summary>Sends a player its view of the war.</summary>
    void SendGuildWarChangedEvent(ulong connectionId, in GuildWarStatusSnapshot status);
}
