// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Hosting.Networking.Columns;
using Nalix.Abstractions;
using Nalix.Abstractions.Networking.Datagrams;
using Nalix.Codec.Pooling;
using Nalix.Environment.Datagrams;
using Nalix.Framework.Memory.Pools;

namespace Carbon.Hosting.Networking.Sinks.Replication;

/// <summary>Cuts a delta batch into datagrams that the transport carries whole, and queues them.</summary>
internal static class EntityDeltaDatagrams
{
    // Every slice is queued before this returns, so the slices of a later tick cannot get between them.
    internal static ValueTask SendAsync(
        DatagramSender sender,
        IDatagramTransport transport,
        DeltaHead head,
        DeltaColumns columns,
        IBufferPoolManager? bufferPool)
    {
        using PacketScope<EntityDeltaBatchEvent> lease = PacketFactory<EntityDeltaBatchEvent>.Acquire();
        EntityDeltaBatchEvent pkt = lease.Value;
        EntityDeltaPacket.Populate(pkt, in head, columns);
        try
        {
            int count = columns.Count;
            int rowsPerSlice = count;
            int bufferLength = pkt.Length;
            if (bufferLength > DatagramEngine.MaxUnfragmentedMessageSize && count > 1)
            {
                rowsPerSlice = RowsPerDatagram(pkt, columns);
                EntityDeltaPacket.Slice(pkt, columns, 0, rowsPerSlice);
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
                        EntityDeltaPacket.Slice(pkt, columns, start, Math.Min(rowsPerSlice, count - start));
                    }

                    int written = pkt.Serialize(buffer.AsSpan(0, bufferLength));
                    ValueTask send = sender.SendAsync(
                        transport, buffer.AsMemory(0, written), DeliveryMethod.UnreliableSequenced, channel: 1, nameof(EntityDeltaBatchEvent));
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
            EntityDeltaPacket.Clear(pkt);
        }
    }

    // Measured on the packet itself: every column adds a fixed number of bytes per row.
    private static int RowsPerDatagram(EntityDeltaBatchEvent pkt, DeltaColumns columns)
    {
        EntityDeltaPacket.Slice(pkt, columns, 0, 1);
        int oneRow = pkt.Length;
        EntityDeltaPacket.Slice(pkt, columns, 0, 2);
        int rowBytes = pkt.Length - oneRow;
        int headBytes = oneRow - rowBytes;
        return Math.Max(1, (DatagramEngine.MaxUnfragmentedMessageSize - headBytes) / rowBytes);
    }
}
