// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Sinks;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Contracts.Items.Storage.S2C;
using Carbon.Host.Networking.Columns;
using Carbon.Maps.Building.Storage;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Host.Networking.Sinks;

/// <summary>Storage chests (ADR-072) and the nearby chests (ADR-123).</summary>
internal sealed class ChestOutboundSink : IChestOutboundSink
{
    private readonly StreamSender _sender;

    public ChestOutboundSink(StreamSender sender) => _sender = sender ?? throw new ArgumentNullException(nameof(sender));

    /// <inheritdoc/>
    public void SendChestChangedEvent(ulong connectionId, in ChestStatusSnapshot status)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchChestChangedEventAsync(conn, status, _sender);
        }
    }

    private static async Task DispatchChestChangedEventAsync(IConnection connection, ChestStatusSnapshot status, StreamSender sender)
    {
        try
        {
            using PacketScope<ChestChangedEvent> lease = PacketFactory<ChestChangedEvent>.Acquire();
            ChestChangedEvent pkt = lease.Value;
            try
            {
                PopulateChestPacket(pkt, in status);
                await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
            }
            finally
            {
                ClearChestPacketArrays(pkt);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(ChestChangedEvent), ex);
        }
    }

    private static void PopulateChestPacket(ChestChangedEvent pkt, in ChestStatusSnapshot status)
    {
        pkt.Status = status.Status;
        pkt.TileX = status.TileX;
        pkt.TileY = status.TileY;
        pkt.Capacity = status.Capacity > 0 ? status.Capacity : (byte)ChestState.SlotCount;

        int occupied = (status.Primary?.OccupiedCount ?? 0) + (status.Secondary?.OccupiedCount ?? 0);
        if (occupied == 0)
        {
            ClearChestPacketArrays(pkt);
            return;
        }

        byte[] slotIndices = new byte[occupied];
        ItemColumns columns = ItemColumns.Create(occupied, freshness: true);
        int k = 0;
        if (status.Primary is not null)
        {
            k = WriteHalfSlots(status.Primary.Slots, slotOffset: 0, k, slotIndices, columns);
        }

        if (status.Secondary is not null)
        {
            _ = WriteHalfSlots(status.Secondary.Slots, slotOffset: ChestState.SlotCount, k, slotIndices, columns);
        }

        pkt.SlotIndices = slotIndices;
        (pkt.ItemIds, pkt.Quantities, pkt.Durabilities) = (columns.ItemIds, columns.Quantities, columns.Durabilities);
        (pkt.UpgradeLevels, pkt.FreshnessSeconds) = (columns.UpgradeLevels, columns.FreshnessSeconds);
        (pkt.EnchantLines, pkt.EnchantCounts, pkt.Sockets) = (columns.EnchantLines, columns.EnchantCounts, columns.Sockets);
    }

    private static int WriteHalfSlots(ReadOnlySpan<StoredItemSlot> slots, int slotOffset, int k, byte[] slotIndices, in ItemColumns columns)
    {
        for (int i = 0; i < slots.Length && k < slotIndices.Length; i++)
        {
            StoredItemSlot s = slots[i];
            if (s.IsEmpty)
            {
                continue;
            }

            slotIndices[k] = (byte)(slotOffset + i);
            columns.Set(k, in s);
            k++;
        }

        return k;
    }

    private static void ClearChestPacketArrays(ChestChangedEvent pkt)
    {
        pkt.SlotIndices = [];
        pkt.ItemIds = [];
        pkt.Quantities = [];
        pkt.Durabilities = [];
        pkt.UpgradeLevels = [];
        pkt.FreshnessSeconds = [];
        pkt.EnchantLines = [];
        pkt.EnchantCounts = [];
        pkt.Sockets = [];
    }

    /// <inheritdoc/>
    public void SendQuickStack(ulong connectionId, int moved)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchQuickStackAsync(conn, moved, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendNearbyStorageChangedEvent(ulong connectionId, ushort[] itemIds, int[] totals)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchNearbyStorageChangedEventAsync(conn, itemIds, totals, _sender);
        }
    }

    private static async Task DispatchQuickStackAsync(IConnection connection, int moved, StreamSender sender)
    {
        try
        {
            using PacketScope<QuickStackItemsReply> lease = PacketFactory<QuickStackItemsReply>.Acquire();
            QuickStackItemsReply pkt = lease.Value;
            pkt.Moved = moved;
            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(QuickStackItemsReply), ex);
        }
    }

    private static async Task DispatchNearbyStorageChangedEventAsync(IConnection connection, ushort[] itemIds, int[] totals, StreamSender sender)
    {
        try
        {
            using PacketScope<NearbyStorageChangedEvent> lease = PacketFactory<NearbyStorageChangedEvent>.Acquire();
            NearbyStorageChangedEvent pkt = lease.Value;
            try
            {
                pkt.ItemIds = itemIds;
                pkt.Totals = totals;
                await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
            }
            finally
            {
                pkt.ItemIds = [];
                pkt.Totals = [];
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(NearbyStorageChangedEvent), ex);
        }
    }
}
