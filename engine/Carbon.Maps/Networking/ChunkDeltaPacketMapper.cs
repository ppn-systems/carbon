// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Maps.Chunks.S2C;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Networking.Columns;
using Carbon.Maps.Streaming;

namespace Carbon.Maps.Networking;

/// <summary>
/// Maps server-side <see cref="ChunkDelta"/> persistence/simulation diffs to and from <see cref="FetchMapChunkReply"/>
/// wire packets without reflection, and supports pooled <see cref="ChunkDeltaColumns"/> staging.
/// </summary>
public static class ChunkDeltaPacketMapper
{
    /// <summary>
    /// Populates an existing (typically pooled) <see cref="FetchMapChunkReply"/> packet directly from a domain
    /// <see cref="ChunkDelta"/> snapshot without allocating an intermediate DTO wrapper.
    /// </summary>
    /// <param name="delta">Source chunk delta.</param>
    /// <param name="target">Destination wire packet to populate.</param>
    /// <param name="isEndOfStream">Whether this packet concludes the stream batch.</param>
    public static void PopulatePacket(ChunkDelta delta, FetchMapChunkReply target, bool isEndOfStream = true) =>
        PopulatePacket(delta, target, new ChunkDeltaColumns(), isEndOfStream);

    /// <summary>
    /// Populates <paramref name="target"/> using caller-rented <see cref="ChunkDeltaColumns"/> so steady-state chunk
    /// streaming allocates no backing column arrays.
    /// </summary>
    /// <param name="delta">Source chunk delta.</param>
    /// <param name="target">Destination wire packet to populate.</param>
    /// <param name="columns">Pooled staging columns owned by the caller.</param>
    /// <param name="isEndOfStream">Whether this packet concludes the stream batch.</param>
    public static void PopulatePacket(ChunkDelta delta, FetchMapChunkReply target, ChunkDeltaColumns columns, bool isEndOfStream = true)
    {
        ArgumentNullException.ThrowIfNull(delta);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(columns);

        columns.PopulateFrom(delta);
        columns.ApplyTo(target, isEndOfStream);
    }

    /// <summary>
    /// Reconstructs a <see cref="ChunkDelta"/> from a received <see cref="FetchMapChunkReply"/> wire packet.
    /// </summary>
    /// <param name="packet">Received chunk delta packet.</param>
    /// <param name="structures">The structures of the world that receives it.</param>
    /// <returns>Hydrated domain <see cref="ChunkDelta"/> ready for <see cref="ChunkWorld2D.ImportDelta"/>.</returns>
    public static ChunkDelta FromPacket(FetchMapChunkReply packet, StructureCatalog structures)
    {
        ArgumentNullException.ThrowIfNull(packet);
        ArgumentNullException.ThrowIfNull(structures);

        ChunkDelta delta = new(packet.ChunkX, packet.ChunkY);

        // Planted trees first, as a delta applies them: their prop states find them.
        PlantedColumns.ReadFrom(packet, delta.Props);
        PropColumns.ReadFrom(packet, delta.Props);
        StructureColumns.ReadFrom(packet, delta.Buildings, structures);
        SiteColumns.ReadFrom(packet, delta.Buildings);
        RecordColumns.ReadFrom(packet, delta.Buildings);
        NoRoofColumns.ReadFrom(packet, delta.Buildings);
        FallenColumns.ReadFrom(packet, delta.Buildings);

        delta.Buildings.DropLeftOutRecords();
        delta.RestoreRevision(packet.Revision);
        return delta;
    }
}
