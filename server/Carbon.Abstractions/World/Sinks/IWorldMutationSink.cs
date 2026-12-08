// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Abstractions.World.Sinks;

/// <summary>
/// Outbound sink for replicated world prop, structure, and construction site state changes.
/// </summary>
public interface IWorldMutationSink
{
    /// <summary>
    /// Broadcasts a natural prop state update to connections in range, with its tree growth stage
    /// (<c>Carbon.Maps.Props.TreeGrowthStage</c>: 0 for every prop that is not a growing tree; ADR-040).
    /// </summary>
    void SendPropChanged(ReadOnlySpan<ulong> recipientConnectionIds, int tileX, int tileY, float durability, bool isDestroyed, byte growthStage);

    /// <summary>Broadcasts a constructed structure update to connections in range.</summary>
    void SendStructureChanged(ReadOnlySpan<ulong> recipientConnectionIds, int tileX, int tileY, byte structureType, byte doorState, bool isDamaged = false);

    /// <summary>Broadcasts a construction site or deconstruction stage / progress update to connections in range.</summary>
    void SendConstructionChanged(
        ReadOnlySpan<ulong> recipientConnectionIds,
        int tileX,
        int tileY,
        byte structureType,
        byte rotation,
        byte stage,
        byte size,
        float progress,
        bool isDeconstruction);
}
