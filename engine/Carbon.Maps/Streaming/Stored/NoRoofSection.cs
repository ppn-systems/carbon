// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Streaming.Stored;

/// <summary>The stored tiles players left open to the sky.</summary>
internal static class NoRoofSection
{
    public static int SizeOf(ChunkDelta delta) => 2 + (delta.RawNoRoof.Count * 2);

    public static void Write(ref ChunkWriter writer, ChunkDelta delta)
    {
        using RentedKeys<int> keys = SortedKeys.Of(delta.RawNoRoof);
        writer.UInt16((ushort)keys.Span.Length);
        foreach (int key in keys.Span)
        {
            writer.UInt16((ushort)key);
        }
    }

    public static void Read(ref ChunkReader reader, ChunkDelta delta)
    {
        int count = reader.UInt16();
        for (int i = 0; i < count; i++)
        {
            _ = delta.RawNoRoof.Add(reader.TileIndex());
        }
    }
}
