// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Streaming.Changes;

namespace Carbon.Maps.Streaming.Stored;

/// <summary>The stored names players gave their structures.</summary>
internal static class NameSection
{
    public static int SizeOf(ChunkContents contents)
    {
        int size = 2;
        foreach (string name in contents.NameEntries.Values)
        {
            size += 2 + 1 + name.Length;
        }

        return size;
    }

    public static void Write(ref ChunkWriter writer, ChunkContents contents)
    {
        using RentedKeys<int> keys = SortedKeys.Of(contents.NameEntries);
        writer.UInt16((ushort)keys.Span.Length);
        foreach (int key in keys.Span)
        {
            string name = contents.NameEntries[key];
            writer.UInt16((ushort)key);
            writer.Byte((byte)name.Length);
            writer.Ascii(name);
        }
    }

    public static void Read(ref ChunkReader reader, ChunkContents contents)
    {
        int count = reader.UInt16();
        for (int i = 0; i < count; i++)
        {
            int key = reader.TileIndex();
            int length = reader.Byte();
            if (length > ChunkContents.MaxStructureNameLength)
            {
                throw new FormatException("Chunk delta structure name is too long.");
            }

            contents.RestoreName(key, reader.Ascii(length));
        }
    }
}
