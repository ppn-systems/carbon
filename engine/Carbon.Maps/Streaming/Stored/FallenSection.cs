// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Streaming.Changes;

namespace Carbon.Maps.Streaming.Stored;

/// <summary>The stored tiles whose banner has fallen (ADR-205 D7).</summary>
internal static class FallenSection
{
    public static int SizeOf(BuildingChanges buildings) => 2 + (buildings.FallenEntries.Count * 2);

    public static void Write(ref ChunkWriter writer, BuildingChanges buildings)
    {
        using RentedKeys<int> keys = SortedKeys.Of(buildings.FallenEntries);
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
            buildings.RestoreFallen(reader.TileIndex());
        }
    }
}
