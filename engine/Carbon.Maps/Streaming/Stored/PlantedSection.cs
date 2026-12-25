// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming.Changes;

namespace Carbon.Maps.Streaming.Stored;

/// <summary>The stored trees players planted on tiles with no prop.</summary>
internal static class PlantedSection
{
    private const int EntrySize = 2 + 1;

    public static int SizeOf(PropChanges props) => 2 + (props.PlantedEntries.Count * EntrySize);

    public static void Write(ref ChunkWriter writer, PropChanges props)
    {
        using RentedKeys<int> keys = SortedKeys.Of(props.PlantedEntries);
        writer.UInt16((ushort)keys.Span.Length);
        foreach (int key in keys.Span)
        {
            writer.UInt16((ushort)key);
            writer.Byte((byte)props.PlantedEntries[key]);
        }
    }

    public static void Read(ref ChunkReader reader, PropChanges props)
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

            props.RestorePlanted(key, type);
        }
    }
}
