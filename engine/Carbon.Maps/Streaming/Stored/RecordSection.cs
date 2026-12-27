// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming.Changes;

namespace Carbon.Maps.Streaming.Stored;

/// <summary>The stored ownership and footprint records of built structures.</summary>
internal static class RecordSection
{
    private const int EntrySize = 2 + 8 + 1 + 1 + 1 + 1 + 8;

    public static int SizeOf(BuildingChanges buildings) => 2 + (buildings.RecordEntries.Count * EntrySize);

    public static void Write(ref ChunkWriter writer, BuildingChanges buildings)
    {
        using RentedKeys<int> keys = SortedKeys.Of(buildings.RecordEntries);
        writer.UInt16((ushort)keys.Span.Length);
        foreach (int key in keys.Span)
        {
            StructureRecord record = buildings.RecordEntries[key];
            writer.UInt16((ushort)key);
            writer.UInt64(record.OwnerId);
            writer.Byte(record.AnchorOffsetX);
            writer.Byte(record.AnchorOffsetY);
            writer.Byte((byte)record.Rotation);
            writer.Byte((byte)record.FloorBeneath);
            writer.UInt64(record.FloorOwnerId);
        }
    }

    public static void Read(ref ChunkReader reader, BuildingChanges buildings)
    {
        int count = reader.UInt16();
        for (int i = 0; i < count; i++)
        {
            int key = reader.TileIndex();
            buildings.RestoreRecord(key, new StructureRecord(
                reader.UInt64(),
                reader.Byte(),
                reader.Byte(),
                (StructureRotation)reader.Byte(),
                (StructureKind)reader.Byte(),
                reader.UInt64()));
        }
    }
}
