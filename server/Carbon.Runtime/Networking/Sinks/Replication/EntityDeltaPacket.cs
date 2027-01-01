// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Runtime.Networking.Columns;

namespace Carbon.Runtime.Networking.Sinks.Replication;

/// <summary>Puts a head and its columns into a leased delta packet, and takes them out again.</summary>
internal static class EntityDeltaPacket
{
    internal static void Populate(EntityDeltaBatchEvent pkt, in DeltaHead head, DeltaColumns columns)
    {
        pkt.ServerTick = head.ServerTick;
        pkt.LastProcessedClientTick = head.LastProcessedClientTick;
        pkt.SelfPositionX = head.SelfX;
        pkt.SelfPositionY = head.SelfY;
        Slice(pkt, columns, 0, columns.Count);
    }

    /// <summary>Points the packet's columns at <paramref name="length"/> rows from <paramref name="start"/>.</summary>
    internal static void Slice(EntityDeltaBatchEvent pkt, DeltaColumns columns, int start, int length)
    {
        pkt.NetworkIds = columns.Ids.Slice(start, length);
        pkt.PositionsX = columns.PositionsX.Slice(start, length);
        pkt.PositionsY = columns.PositionsY.Slice(start, length);
        pkt.VelocitiesX = columns.VelocitiesX.Slice(start, length);
        pkt.VelocitiesY = columns.VelocitiesY.Slice(start, length);
        pkt.CurrentHealths = columns.Healths.Slice(start, length);
        pkt.JumpHeights = columns.JumpHeights.Slice(start, length);
        pkt.VisualEffects = columns.VisualEffects.Slice(start, length);
    }

    // The columns go back to the pool after the send; the (possibly pooled) packet must not keep pointing at them.
    internal static void Clear(EntityDeltaBatchEvent pkt)
    {
        pkt.NetworkIds = ReadOnlyMemory<ulong>.Empty;
        pkt.PositionsX = ReadOnlyMemory<float>.Empty;
        pkt.PositionsY = ReadOnlyMemory<float>.Empty;
        pkt.VelocitiesX = ReadOnlyMemory<float>.Empty;
        pkt.VelocitiesY = ReadOnlyMemory<float>.Empty;
        pkt.CurrentHealths = ReadOnlyMemory<float>.Empty;
        pkt.JumpHeights = ReadOnlyMemory<float>.Empty;
        pkt.VisualEffects = ReadOnlyMemory<ushort>.Empty;
    }
}
