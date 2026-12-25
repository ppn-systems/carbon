// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building.Furnaces;

namespace Carbon.Maps.Streaming.Stored;

/// <summary>The stored contents of standing furnaces.</summary>
internal static class FurnaceSection
{
    public static int SizeOf(ChunkDelta delta) => 2 + (delta.RawFurnaces.Count * (2 + FurnaceForm.Size));

    public static void Write(ref ChunkWriter writer, ChunkDelta delta)
    {
        using RentedKeys<int> keys = SortedKeys.Of(delta.RawFurnaces);
        writer.UInt16((ushort)keys.Span.Length);
        foreach (int key in keys.Span)
        {
            FurnaceState furnace = delta.RawFurnaces[key];
            writer.UInt16((ushort)key);
            FurnaceForm.Write(ref writer, in furnace);
        }
    }

    public static void Read(ref ChunkReader reader, ChunkDelta delta)
    {
        int count = reader.UInt16();
        for (int i = 0; i < count; i++)
        {
            int key = reader.TileIndex();
            delta.RawFurnaces[key] = FurnaceForm.Read(ref reader);
        }
    }
}
