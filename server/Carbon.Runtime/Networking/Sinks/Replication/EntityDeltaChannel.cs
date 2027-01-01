// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Snapshots.Entities;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Runtime.Networking.Columns;
using Nalix.Abstractions.Networking;
using Nalix.Abstractions.Networking.Datagrams;
using Nalix.Codec.Pooling;
using Nalix.Framework.Memory.Objects;
using Nalix.Framework.Memory.Pools;

namespace Carbon.Runtime.Networking.Sinks.Replication;

/// <summary>
/// Which way a delta batch goes: datagrams where the connection has them, its stream otherwise. The rows are copied into
/// pooled columns that go back after the send.
/// </summary>
internal sealed class EntityDeltaChannel(StreamSender sender, DatagramSender datagrams)
{
    private readonly TypedObjectPool<DeltaColumns> _columns = ObjectPool.Default.CreateTypedPool<DeltaColumns>();

    public void Send(ulong connectionId, in DeltaHead head, ReadOnlySpan<EntityDeltaEntry> entries)
    {
        IConnection? stream = null;
        if (!sender.TryResolveDatagram(connectionId, out IDatagramTransport? datagram) &&
            (!sender.TryResolveConnection(connectionId, out stream) || stream is null))
        {
            return;
        }

        DeltaColumns columns;
        if (entries.Length == 0)
        {
            columns = DeltaColumns.Empty;
        }
        else
        {
            columns = _columns.Get();
            columns.CopyFrom(entries);
        }

        if (datagram is not null)
        {
            _ = this.OverDatagramsAsync(datagram, head, columns);
            return;
        }

        _ = this.OverStreamAsync(stream!, head, columns);
    }

    private async Task OverDatagramsAsync(IDatagramTransport transport, DeltaHead head, DeltaColumns columns)
    {
        try
        {
            await EntityDeltaDatagrams.SendAsync(datagrams, transport, head, columns, sender.ResolveBufferPool()).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(EntityDeltaBatchEvent), ex);
        }
        finally
        {
            this.Return(columns);
        }
    }

    private async Task OverStreamAsync(IConnection connection, DeltaHead head, DeltaColumns columns)
    {
        try
        {
            using PacketScope<EntityDeltaBatchEvent> lease = PacketFactory<EntityDeltaBatchEvent>.Acquire();
            EntityDeltaPacket.Populate(lease.Value, in head, columns);
            try
            {
                await StreamSender.WriteAsync(connection, lease.Value).ConfigureAwait(false);
            }
            finally
            {
                EntityDeltaPacket.Clear(lease.Value);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(EntityDeltaBatchEvent), ex);
        }
        finally
        {
            this.Return(columns);
        }
    }

    private void Return(DeltaColumns columns)
    {
        if (!ReferenceEquals(columns, DeltaColumns.Empty))
        {
            _columns.Return(columns);
        }
    }
}
