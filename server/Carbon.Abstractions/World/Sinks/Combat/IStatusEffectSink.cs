// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World.Snapshots.Player;

namespace Carbon.Abstractions.World.Sinks.Combat;

/// <summary>
/// Outbound sink for owning-player active status effect synchronization.
/// </summary>
public interface IStatusEffectSink
{
    /// <summary>
    /// Sends the owner's full list of active status effects (ADR-029 D9). Sent only when the list changed, never per tick.
    /// </summary>
    void SendStatusEffects(ulong connectionId, ReadOnlySpan<StatusEffectEntry> entries);
}
