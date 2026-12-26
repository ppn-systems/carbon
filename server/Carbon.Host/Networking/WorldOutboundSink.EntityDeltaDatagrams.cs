// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Contracts.Entities.S2C;
using Carbon.Host.Networking.Columns;
using Nalix.Abstractions;
using Nalix.Abstractions.Networking.Datagrams;
using Nalix.Codec.Pooling;
using Nalix.Environment.Datagrams;
using Nalix.Framework.Memory.Objects;
using Nalix.Framework.Memory.Pools;

namespace Carbon.Host.Networking;

// A datagram holds one unfragmented message, so a crowd's delta goes out as several batches of the same tick. Every slice
// repeats the tick, the input acknowledgement and the own position, and the slices keep the rows in order.
internal sealed partial class WorldOutboundSink
{
    private static async Task DispatchEntityDeltaBatchDatagramAsync(
        DatagramSender datagrams,
        IDatagramTransport transport,
        ulong serverTick,
        uint lastProcessedClientTick,
        float selfX,
        float selfY,
        DeltaColumns columns,
        TypedObjectPool<DeltaColumns> pool,
        IBufferPoolManager? bufferPool,
        StreamSender sender)
    {
        try
        {
            await SendEntityDeltaSlicesAsync(datagrams, transport, serverTick, lastProcessedClientTick, selfX, selfY, columns, bufferPool).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(EntityDeltaBatch), ex);
        }
        finally
        {
            if (!ReferenceEquals(columns, DeltaColumns.Empty))
            {
                pool.Return(columns);
            }
        }
    }

    // Every slice is queued before this returns, so the slices of a later tick cannot get between them.
    internal static ValueTask SendEntityDeltaSlicesAsync(
        DatagramSender sender,
        IDatagramTransport transport,
        ulong serverTick,
        uint lastProcessedClientTick,
        float selfX,
        float selfY,
        DeltaColumns columns,
        IBufferPoolManager? bufferPool)
    {
        using PacketScope<EntityDeltaBatch> lease = PacketFactory<EntityDeltaBatch>.Acquire();
        EntityDeltaBatch pkt = lease.Value;
        PopulateEntityDeltaBatch(pkt, serverTick, lastProcessedClientTick, selfX, selfY, columns);
        try
        {
            int count = columns.Count;
            int rowsPerSlice = count;
            int bufferLength = pkt.Length;
            if (bufferLength > DatagramEngine.MaxUnfragmentedMessageSize && count > 1)
            {
                rowsPerSlice = RowsPerDatagram(pkt, columns);
                SliceColumns(pkt, columns, 0, rowsPerSlice);
                bufferLength = pkt.Length;
            }

            List<Task>? pending = null;
            byte[] buffer = StreamSender.RentBuffer(bufferPool, bufferLength);
            try
            {
                int start = 0;
                do
                {
                    if (rowsPerSlice < count)
                    {
                        SliceColumns(pkt, columns, start, Math.Min(rowsPerSlice, count - start));
                    }

                    int written = pkt.Serialize(buffer.AsSpan(0, bufferLength));
                    ValueTask send = sender.SendAsync(
                        transport, buffer.AsMemory(0, written), DeliveryMethod.UnreliableSequenced, channel: 1, nameof(EntityDeltaBatch));
                    if (!send.IsCompletedSuccessfully)
                    {
                        pending ??= ListPool<Task>.Instance.Rent(4);
                        pending.Add(send.AsTask());
                    }

                    start += rowsPerSlice;
                }
                while (start < count);
            }
            finally
            {
                StreamSender.ReturnBuffer(bufferPool, buffer);
            }

            return pending is null ? ValueTask.CompletedTask : StreamSender.AwaitAllAsync(pending);
        }
        finally
        {
            ClearColumns(pkt);
        }
    }

    // Measured on the packet itself: every column adds a fixed number of bytes per row.
    private static int RowsPerDatagram(EntityDeltaBatch pkt, DeltaColumns columns)
    {
        SliceColumns(pkt, columns, 0, 1);
        int oneRow = pkt.Length;
        SliceColumns(pkt, columns, 0, 2);
        int rowBytes = pkt.Length - oneRow;
        int headBytes = oneRow - rowBytes;
        return Math.Max(1, (DatagramEngine.MaxUnfragmentedMessageSize - headBytes) / rowBytes);
    }

    private static void SliceColumns(EntityDeltaBatch pkt, DeltaColumns columns, int start, int length)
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
}
