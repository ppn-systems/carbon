// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building.Furnaces;
using Carbon.Maps.Streaming.Changes;

namespace Carbon.Maps.Streaming.Stored;

/// <summary>The stored contents of standing furnaces.</summary>
internal static class FurnaceSection
{
    public static int SizeOf(ChunkContents contents) => 2 + (contents.FurnaceEntries.Count * (2 + FurnaceForm.Size));

    public static void Write(ref ChunkWriter writer, ChunkContents contents)
    {
        using RentedKeys<int> keys = SortedKeys.Of(contents.FurnaceEntries);
        writer.UInt16((ushort)keys.Span.Length);
        foreach (int key in keys.Span)
        {
            FurnaceState furnace = contents.FurnaceEntries[key];
            writer.UInt16((ushort)key);
            FurnaceForm.Write(ref writer, in furnace);
        }
    }

    public static void Read(ref ChunkReader reader, ChunkContents contents)
    {
        int count = reader.UInt16();
        for (int i = 0; i < count; i++)
        {
            int key = reader.TileIndex();
            contents.RestoreFurnace(key, FurnaceForm.Read(ref reader));
        }
    }
}
