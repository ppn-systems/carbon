// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Sinks.Environment;
using Carbon.Abstractions.World.Snapshots.Environment;
using Carbon.Contracts.Common.Items;
using Carbon.Contracts.Items.Storage;
using Carbon.Contracts.Items.Storage.S2C;
using Carbon.Maps.Building.Storage;
using Carbon.Runtime.Networking.Rows;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Runtime.Networking.Sinks.Environment;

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
            PopulateChestPacket(pkt, in status);
            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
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
        ItemSlotWire[] slots = occupied == 0 ? [] : new ItemSlotWire[occupied];
        int k = 0;
        if (status.Primary is not null)
        {
            k = WriteHalfSlots(status.Primary.Slots, slotOffset: 0, k, slots);
        }

        if (status.Secondary is not null)
        {
            _ = WriteHalfSlots(status.Secondary.Slots, slotOffset: ChestState.SlotCount, k, slots);
        }

        pkt.Slots = slots;
    }

    private static int WriteHalfSlots(ReadOnlySpan<StoredItemSlot> half, int slotOffset, int k, ItemSlotWire[] slots)
    {
        for (int i = 0; i < half.Length && k < slots.Length; i++)
        {
            StoredItemSlot slot = half[i];
            if (!slot.IsEmpty)
            {
                slots[k++] = slot.ToSlotWire(slotOffset + i);
            }
        }

        return k;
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
    public void SendNearbyStorageChangedEvent(ulong connectionId, NearbyItemWire[] items)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchNearbyStorageChangedEventAsync(conn, items, _sender);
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

    private static async Task DispatchNearbyStorageChangedEventAsync(IConnection connection, NearbyItemWire[] items, StreamSender sender)
    {
        try
        {
            using PacketScope<NearbyStorageChangedEvent> lease = PacketFactory<NearbyStorageChangedEvent>.Acquire();
            NearbyStorageChangedEvent pkt = lease.Value;
            pkt.Items = items;
            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(NearbyStorageChangedEvent), ex);
        }
    }
}
