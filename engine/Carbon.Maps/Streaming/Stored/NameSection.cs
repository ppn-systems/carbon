// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Maps.Streaming.Stored;

/// <summary>The stored names players gave their structures.</summary>
internal static class NameSection
{
    public static int SizeOf(ChunkDelta delta)
    {
        int size = 2;
        foreach (string name in delta.RawNames.Values)
        {
            size += 2 + 1 + name.Length;
        }

        return size;
    }

    public static void Write(ref ChunkWriter writer, ChunkDelta delta)
    {
        using RentedKeys<int> keys = SortedKeys.Of(delta.RawNames);
        writer.UInt16((ushort)keys.Span.Length);
        foreach (int key in keys.Span)
        {
            string name = delta.RawNames[key];
            writer.UInt16((ushort)key);
            writer.Byte((byte)name.Length);
            writer.Ascii(name);
        }
    }

    public static void Read(ref ChunkReader reader, ChunkDelta delta)
    {
        int count = reader.UInt16();
        for (int i = 0; i < count; i++)
        {
            int key = reader.TileIndex();
            int length = reader.Byte();
            if (length > ChunkDelta.MaxStructureNameLength)
            {
                throw new FormatException("Chunk delta structure name is too long.");
            }

            delta.RawNames[key] = reader.Ascii(length);
        }
    }
}
