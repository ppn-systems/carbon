// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Streaming.Changes;

namespace Carbon.Maps.Streaming.Stored;

/// <summary>The stored times of the real clock at which broken props come back.</summary>
internal static class RestoreSection
{
    private const int EntrySize = 2 + 8;

    public static int SizeOf(PropRestores restores) => 2 + (restores.Count * EntrySize);

    public static void Write(ref ChunkWriter writer, PropRestores restores)
    {
        using RentedKeys<int> keys = SortedKeys.Of(restores.Entries);
        writer.UInt16((ushort)keys.Span.Length);
        foreach (int key in keys.Span)
        {
            writer.UInt16((ushort)key);
            writer.Int64(restores.Entries[key]);
        }
    }

    public static void Read(ref ChunkReader reader, PropRestores restores)
    {
        int count = reader.UInt16();
        for (int i = 0; i < count; i++)
        {
            int key = reader.TileIndex();
            restores.Restore(key, reader.Int64());
        }
    }
}
