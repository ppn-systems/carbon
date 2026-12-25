// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building.Structures;

namespace Carbon.Maps.Streaming.Stored;

/// <summary>The stored ownership and footprint records of built structures.</summary>
internal static class RecordSection
{
    private const int EntrySize = 2 + 8 + 1 + 1 + 1 + 1 + 8;

    public static int SizeOf(ChunkDelta delta) => 2 + (delta.RawRecords.Count * EntrySize);

    public static void Write(ref ChunkWriter writer, ChunkDelta delta)
    {
        using RentedKeys<int> keys = SortedKeys.Of(delta.RawRecords);
        writer.UInt16((ushort)keys.Span.Length);
        foreach (int key in keys.Span)
        {
            StructureRecord record = delta.RawRecords[key];
            writer.UInt16((ushort)key);
            writer.UInt64(record.OwnerId);
            writer.Byte(record.AnchorOffsetX);
            writer.Byte(record.AnchorOffsetY);
            writer.Byte((byte)record.Rotation);
            writer.Byte((byte)record.FloorBeneath);
            writer.UInt64(record.FloorOwnerId);
        }
    }

    public static void Read(ref ChunkReader reader, ChunkDelta delta)
    {
        int count = reader.UInt16();
        for (int i = 0; i < count; i++)
        {
            int key = reader.TileIndex();
            delta.RawRecords[key] = new StructureRecord(
                reader.UInt64(),
                reader.Byte(),
                reader.Byte(),
                (StructureRotation)reader.Byte(),
                (StructureKind)reader.Byte(),
                reader.UInt64());
        }
    }
}
