// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Contracts.Items.S2C;
using Carbon.Maps.Building.Storage;
using Microsoft.Extensions.Logging;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Host.Networking;

// Storage chests (ADR-072): one pooled ChestStatus per watching player.
internal sealed partial class WorldOutboundSink
{
    /// <inheritdoc/>
    public void SendChestStatus(ulong connectionId, in ChestStatusSnapshot status)
    {
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchChestStatusAsync(conn, status, _logger);
        }
    }

    private static async Task DispatchChestStatusAsync(IConnection connection, ChestStatusSnapshot status, ILogger logger)
    {
        try
        {
            using PacketScope<ChestStatus> lease = PacketFactory<ChestStatus>.Acquire();
            ChestStatus pkt = lease.Value;
            try
            {
                PopulateChestPacket(pkt, in status);
                await SendStreamAsync(connection, pkt).ConfigureAwait(false);
            }
            finally
            {
                ClearChestPacketArrays(pkt);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(ChestStatus), ex);
        }
    }

    private static void PopulateChestPacket(ChestStatus pkt, in ChestStatusSnapshot status)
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
        ushort[] itemIds = new ushort[occupied];
        int[] quantities = new int[occupied];
        float[] durabilities = new float[occupied];
        byte[] upgradeLevels = new byte[occupied];
        float[] freshnessSeconds = new float[occupied];
        ulong[] enchantLines = new ulong[occupied];
        byte[] enchantCounts = new byte[occupied];
        ushort[] sockets = new ushort[occupied];

        int k = 0;
        if (status.Primary is not null)
        {
            k = WriteHalfSlots(status.Primary.Slots, slotOffset: 0, k, occupied, slotIndices, itemIds, quantities, durabilities, upgradeLevels, freshnessSeconds, enchantLines, enchantCounts, sockets);
        }

        if (status.Secondary is not null)
        {
            _ = WriteHalfSlots(status.Secondary.Slots, slotOffset: ChestState.SlotCount, k, occupied, slotIndices, itemIds, quantities, durabilities, upgradeLevels, freshnessSeconds, enchantLines, enchantCounts, sockets);
        }

        pkt.SlotIndices = slotIndices;
        pkt.ItemIds = itemIds;
        pkt.Quantities = quantities;
        pkt.Durabilities = durabilities;
        pkt.UpgradeLevels = upgradeLevels;
        pkt.FreshnessSeconds = freshnessSeconds;
        pkt.EnchantLines = enchantLines;
        pkt.EnchantCounts = enchantCounts;
        pkt.Sockets = sockets;
    }

    private static int WriteHalfSlots(
        ReadOnlySpan<StoredItemSlot> slots,
        int slotOffset,
        int k,
        int occupied,
        byte[] slotIndices,
        ushort[] itemIds,
        int[] quantities,
        float[] durabilities,
        byte[] upgradeLevels,
        float[] freshnessSeconds,
        ulong[] enchantLines,
        byte[] enchantCounts,
        ushort[] sockets)
    {
        for (int i = 0; i < slots.Length && k < occupied; i++)
        {
            StoredItemSlot s = slots[i];
            if (s.IsEmpty)
            {
                continue;
            }

            slotIndices[k] = (byte)(slotOffset + i);
            itemIds[k] = s.ItemId;
            quantities[k] = s.Quantity;
            durabilities[k] = s.Durability;
            upgradeLevels[k] = s.UpgradeLevel;
            freshnessSeconds[k] = s.FreshnessSeconds;
            enchantLines[k] = s.EnchantLines;
            enchantCounts[k] = s.EnchantCount;
            sockets[k] = s.Sockets;
            k++;
        }

        return k;
    }

    private static void ClearChestPacketArrays(ChestStatus pkt)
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
}
