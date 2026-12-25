// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Props;

namespace Carbon.Maps.Streaming.Stored;

/// <summary>The stored trees players planted on tiles with no prop.</summary>
internal static class PlantedSection
{
    private const int EntrySize = 2 + 1;

    public static int SizeOf(ChunkDelta delta) => 2 + (delta.RawPlanted.Count * EntrySize);

    public static void Write(ref ChunkWriter writer, ChunkDelta delta)
    {
        using RentedKeys<int> keys = SortedKeys.Of(delta.RawPlanted);
        writer.UInt16((ushort)keys.Span.Length);
        foreach (int key in keys.Span)
        {
            writer.UInt16((ushort)key);
            writer.Byte((byte)delta.RawPlanted[key]);
        }
    }

    public static void Read(ref ChunkReader reader, ChunkDelta delta)
    {
        int count = reader.UInt16();
        for (int i = 0; i < count; i++)
        {
            int key = reader.TileIndex();
            MapPropKind type = (MapPropKind)reader.Byte();
            if (!MapProp.IsTree(type))
            {
                throw new FormatException("Chunk delta planted prop is not a tree.");
            }

            delta.RawPlanted[key] = type;
        }
    }
}
