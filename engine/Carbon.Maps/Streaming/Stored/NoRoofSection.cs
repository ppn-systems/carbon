// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Streaming.Changes;

namespace Carbon.Maps.Streaming.Stored;

/// <summary>The stored tiles players left open to the sky.</summary>
internal static class NoRoofSection
{
    public static int SizeOf(BuildingChanges buildings) => 2 + (buildings.NoRoofEntries.Count * 2);

    public static void Write(ref ChunkWriter writer, BuildingChanges buildings)
    {
        using RentedKeys<int> keys = SortedKeys.Of(buildings.NoRoofEntries);
        writer.UInt16((ushort)keys.Span.Length);
        foreach (int key in keys.Span)
        {
            writer.UInt16((ushort)key);
        }
    }

    public static void Read(ref ChunkReader reader, BuildingChanges buildings)
    {
        int count = reader.UInt16();
        for (int i = 0; i < count; i++)
        {
            buildings.RestoreNoRoof(reader.TileIndex());
        }
    }
}
