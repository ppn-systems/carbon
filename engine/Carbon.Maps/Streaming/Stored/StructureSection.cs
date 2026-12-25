// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building.Structures;

namespace Carbon.Maps.Streaming.Stored;

/// <summary>The stored structures: only what can change on a tile; the rest comes from the catalog that loads them.</summary>
internal static class StructureSection
{
    private const int EntrySize = 2 + 1 + 1 + 1 + 4;

    public static int SizeOf(ChunkDelta delta) => 2 + (delta.RawStructures.Count * EntrySize);

    public static void Write(ref ChunkWriter writer, ChunkDelta delta)
    {
        using RentedKeys<int> keys = SortedKeys.Of(delta.RawStructures);
        writer.UInt16((ushort)keys.Span.Length);
        foreach (int key in keys.Span)
        {
            StructureTile tile = delta.RawStructures[key];
            writer.UInt16((ushort)key);
            writer.Byte((byte)tile.Type);
            writer.Byte((byte)(
                (tile.Destructibility.IsDestroyed ? 1 : 0) |
                (tile.DoorState == DoorState.Open ? 2 : 0) |
                (tile.DoorState == DoorState.HoldOpen ? 4 : 0)));
            writer.Byte((byte)tile.Connectivity);
            writer.Single(tile.Destructibility.CurrentDurability);
        }
    }

    public static void Read(ref ChunkReader reader, ChunkDelta delta, StructureCatalog catalog)
    {
        int count = reader.UInt16();
        for (int i = 0; i < count; i++)
        {
            int key = reader.TileIndex();
            StructureKind kind = (StructureKind)reader.Byte();
            byte flags = reader.Byte();
            WallConnectivityMask connectivity = (WallConnectivityMask)reader.Byte();
            float durability = reader.Single();
            if (!catalog.TryGet(kind, out StructureDefinition definition))
            {
                delta.LeaveOutStructure(key);
                continue;
            }

            DoorState door = (flags & 4) != 0 ? DoorState.HoldOpen : (flags & 2) != 0 ? DoorState.Open : DoorState.Closed;
            delta.RawStructures[key] = definition.RestoreTile(durability, (flags & 1) != 0, door, connectivity);
        }
    }
}
