// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Farming;

namespace Carbon.Abstractions.World.Sinks.Environment;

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

    /// <summary>Broadcasts the state of a structure's tile, its no-roof mark included, to connections in range.</summary>
    void SendStructureChanged(ReadOnlySpan<ulong> recipientConnectionIds, int tileX, int tileY, byte structureType, byte doorState, bool isDamaged, bool noRoof);

    /// <summary>
    /// Tells one builder that a placement was refused, or their building work stands still, without a request waiting for
    /// the answer: the reason is one of the statuses of a refused placement.
    /// </summary>
    void SendBuildRefusal(ulong connectionId, OpStatus status);

    /// <summary>Sends one changed farm plot to connections in range (ADR-103).</summary>
    void SendFarmPlot(ReadOnlySpan<ulong> recipientConnectionIds, FarmPlotWire plot);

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
