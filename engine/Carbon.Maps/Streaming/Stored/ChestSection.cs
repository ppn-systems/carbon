// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Building.Storage;

namespace Carbon.Maps.Streaming.Stored;

/// <summary>The stored chest contents, one entry per occupied slot.</summary>
internal static class ChestSection
{
    private const int HeaderSize = 2 + 1 + 8;
    private const int SlotSize = 1 + 2 + 4 + 8 + 4 + 1 + 4 + 8 + 1 + 2;

    public static int SizeOf(ChunkDelta delta)
    {
        int size = 2;
        foreach (ChestState chest in delta.RawChests.Values)
        {
            size += HeaderSize + (chest.OccupiedCount * SlotSize);
        }

        return size;
    }

    public static void Write(ref ChunkWriter writer, ChunkDelta delta)
    {
        using RentedKeys<int> keys = SortedKeys.Of(delta.RawChests);
        writer.UInt16((ushort)keys.Span.Length);
        foreach (int key in keys.Span)
        {
            ChestState chest = delta.RawChests[key];
            writer.UInt16((ushort)key);
            writer.Byte((byte)chest.OccupiedCount);
            writer.Int64(chest.FilledAtUnixMs);
            ReadOnlySpan<StoredItemSlot> slots = chest.Slots;
            for (int i = 0; i < slots.Length; i++)
            {
                if (!slots[i].IsEmpty)
                {
                    writer.Byte((byte)i);
                    WriteSlot(ref writer, slots[i]);
                }
            }
        }
    }

    public static void Read(ref ChunkReader reader, ChunkDelta delta)
    {
        int count = reader.UInt16();
        for (int i = 0; i < count; i++)
        {
            int key = reader.TileIndex();
            int occupied = reader.Byte();
            ChestState chest = new() { FilledAtUnixMs = reader.Int64() };
            for (int c = 0; c < occupied; c++)
            {
                byte slot = reader.Byte();
                if (slot >= ChestState.SlotCount)
                {
                    throw new FormatException("Chunk delta chest slot index out of range.");
                }

                chest.SetSlot(slot, ReadSlot(ref reader));
            }

            if (!chest.IsBlank)
            {
                delta.RawChests[key] = chest;
            }
        }
    }

    private static void WriteSlot(ref ChunkWriter writer, in StoredItemSlot slot)
    {
        writer.UInt16(slot.ItemId);
        writer.Int32(slot.Quantity);
        writer.UInt64(slot.InstanceId);
        writer.Single(slot.Durability);
        writer.Byte(slot.UpgradeLevel);
        writer.Single(slot.FreshnessSeconds);
        writer.UInt64(slot.EnchantLines);
        writer.Byte(slot.EnchantCount);
        writer.UInt16(slot.Sockets);
    }

    private static StoredItemSlot ReadSlot(ref ChunkReader reader) => new(
        reader.UInt16(),
        reader.Int32(),
        reader.UInt64(),
        NonNegative(reader.Single()),
        reader.Byte(),
        NonNegative(reader.Single()),
        reader.UInt64(),
        reader.Byte(),
        reader.UInt16());

    private static float NonNegative(float value) => float.IsFinite(value) && value >= 0f ? value : 0f;
}
