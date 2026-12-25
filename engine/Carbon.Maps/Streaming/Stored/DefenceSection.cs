// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Defence;
using Carbon.Maps.Building.Furnaces;
using Carbon.Maps.Building.Structures;

namespace Carbon.Maps.Streaming.Stored;

/// <summary>
/// What battles left behind: the broken structures and the marks of the guard posts. The section trails the others and
/// is written only while there is something in it (ADR-096 D8).
/// </summary>
internal static class DefenceSection
{
    private const int RuinSize = 2 + 1 + 1 + 8 + 1 + 1 + FurnaceForm.Size;
    private const int FloorSize = 1 + 8;
    private const int MarkSize = 2 + 8 + 16 + 1 + 4;

    public static int SizeOf(ChunkDelta delta)
    {
        if (delta.RawRuins.Count == 0 && delta.RawMarks.Count == 0)
        {
            return 0;
        }

        int size = 2 + 2 + (delta.RawMarks.Count * MarkSize);
        foreach (DefenceRuin ruin in delta.RawRuins.Values)
        {
            size += RuinSize + (ruin.Width * ruin.Height * FloorSize);
        }

        return size;
    }

    public static void Write(ref ChunkWriter writer, ChunkDelta delta, ulong currentTick)
    {
        if (delta.RawRuins.Count == 0 && delta.RawMarks.Count == 0)
        {
            return;
        }

        WriteRuins(ref writer, delta);
        WriteMarks(ref writer, delta, currentTick);
    }

    public static void Read(ref ChunkReader reader, ChunkDelta delta, ulong currentTick)
    {
        ReadRuins(ref reader, delta);
        ReadMarks(ref reader, delta, currentTick);
    }

    private static void WriteRuins(ref ChunkWriter writer, ChunkDelta delta)
    {
        using RentedKeys<int> keys = SortedKeys.Of(delta.RawRuins);
        writer.UInt16((ushort)keys.Span.Length);
        foreach (int key in keys.Span)
        {
            DefenceRuin ruin = delta.RawRuins[key];
            writer.UInt16((ushort)key);
            writer.Byte((byte)ruin.Type);
            writer.Byte((byte)ruin.Rotation);
            writer.UInt64(ruin.OwnerId);
            writer.Byte((byte)ruin.Width);
            writer.Byte((byte)ruin.Height);
            FurnaceForm.Write(ref writer, ruin.Furnace);
            for (int i = 0; i < ruin.Width * ruin.Height; i++)
            {
                writer.Byte((byte)ruin.Floors[i].Type);
                writer.UInt64(ruin.Floors[i].OwnerId);
            }
        }
    }

    private static void WriteMarks(ref ChunkWriter writer, ChunkDelta delta, ulong currentTick)
    {
        using RentedKeys<(int Index, ulong OwnerId)> keys = SortedKeys.Of(delta.RawMarks);
        writer.UInt16((ushort)keys.Span.Length);
        foreach ((int Index, ulong OwnerId) key in keys.Span)
        {
            DefenceMark mark = delta.RawMarks[key];
            writer.UInt16((ushort)key.Index);
            writer.UInt64(mark.OwnerId);
            writer.Guid(mark.CharacterId);
            writer.Byte((byte)((mark.IsActive ? 1 : 0) | (mark.IsHornOwed ? 2 : 0)));
            ulong left = mark.CooldownUntilTick > currentTick ? mark.CooldownUntilTick - currentTick : 0UL;
            writer.UInt32((uint)Math.Min(left, uint.MaxValue));
        }
    }

    private static void ReadRuins(ref ChunkReader reader, ChunkDelta delta)
    {
        int count = reader.UInt16();
        for (int i = 0; i < count; i++)
        {
            int key = reader.TileIndex();
            StructureKind type = (StructureKind)reader.Byte();
            StructureRotation rotation = (StructureRotation)reader.Byte();
            ulong owner = reader.UInt64();
            int width = reader.Byte();
            int height = reader.Byte();
            if (width is < 1 or > ConstructionSite.MaxFootprintSide || height is < 1 or > ConstructionSite.MaxFootprintSide)
            {
                throw new FormatException("Chunk delta ruin is malformed.");
            }

            FurnaceState furnace = FurnaceForm.Read(ref reader);
            CoveredFloor[] floors = new CoveredFloor[width * height];
            for (int f = 0; f < floors.Length; f++)
            {
                floors[f] = new CoveredFloor((StructureKind)reader.Byte(), reader.UInt64());
            }

            delta.RawRuins[key] = new DefenceRuin(type, rotation, owner, width, height, floors, furnace);
        }
    }

    private static void ReadMarks(ref ChunkReader reader, ChunkDelta delta, ulong currentTick)
    {
        int count = reader.UInt16();
        for (int i = 0; i < count; i++)
        {
            int key = reader.TileIndex();
            ulong owner = reader.UInt64();
            Guid character = reader.Guid();
            byte flags = reader.Byte();
            uint left = reader.UInt32();
            delta.RawMarks[(key, owner)] = new DefenceMark(
                owner,
                character,
                (flags & 1) != 0,
                (flags & 2) != 0,
                left > 0U ? currentTick + left : 0UL);
        }
    }
}
