// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Defence;
using Carbon.Maps.Building.Furnaces;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming.Changes;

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

    public static int SizeOf(BattleTraces battle)
    {
        if (battle.RuinEntries.Count == 0 && battle.MarkEntries.Count == 0)
        {
            return 0;
        }

        int size = 2 + 2 + (battle.MarkEntries.Count * MarkSize);
        foreach (DefenceRuin ruin in battle.RuinEntries.Values)
        {
            size += RuinSize + (ruin.Footprint.Width * ruin.Footprint.Height * FloorSize);
        }

        return size;
    }

    public static void Write(ref ChunkWriter writer, BattleTraces battle, ulong currentTick)
    {
        if (battle.RuinEntries.Count == 0 && battle.MarkEntries.Count == 0)
        {
            return;
        }

        WriteRuins(ref writer, battle);
        WriteMarks(ref writer, battle, currentTick);
    }

    public static void Read(ref ChunkReader reader, BattleTraces battle, int chunkX, int chunkY, ulong currentTick)
    {
        ReadRuins(ref reader, battle, chunkX, chunkY);
        ReadMarks(ref reader, battle, currentTick);
    }

    private static void WriteRuins(ref ChunkWriter writer, BattleTraces battle)
    {
        using RentedKeys<int> keys = SortedKeys.Of(battle.RuinEntries);
        writer.UInt16((ushort)keys.Span.Length);
        foreach (int key in keys.Span)
        {
            DefenceRuin ruin = battle.RuinEntries[key];
            writer.UInt16((ushort)key);
            writer.Byte((byte)ruin.Type);
            writer.Byte((byte)ruin.Rotation);
            writer.UInt64(ruin.OwnerId);
            writer.Byte((byte)ruin.Footprint.Width);
            writer.Byte((byte)ruin.Footprint.Height);
            FurnaceForm.Write(ref writer, ruin.Furnace);
            for (int i = 0; i < ruin.Footprint.Width * ruin.Footprint.Height; i++)
            {
                writer.Byte((byte)ruin.Floors[i].Type);
                writer.UInt64(ruin.Floors[i].OwnerId);
            }
        }
    }

    private static void WriteMarks(ref ChunkWriter writer, BattleTraces battle, ulong currentTick)
    {
        using RentedKeys<(int Index, ulong OwnerId)> keys = SortedKeys.Of(battle.MarkEntries);
        writer.UInt16((ushort)keys.Span.Length);
        foreach ((int Index, ulong OwnerId) key in keys.Span)
        {
            DefenceMark mark = battle.MarkEntries[key];
            writer.UInt16((ushort)key.Index);
            writer.UInt64(mark.OwnerId);
            writer.Guid(mark.CharacterId);
            writer.Byte((byte)((mark.IsActive ? 1 : 0) | (mark.IsHornOwed ? 2 : 0)));
            ulong left = mark.CooldownUntilTick > currentTick ? mark.CooldownUntilTick - currentTick : 0UL;
            writer.UInt32((uint)Math.Min(left, uint.MaxValue));
        }
    }

    private static void ReadRuins(ref ChunkReader reader, BattleTraces battle, int chunkX, int chunkY)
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

            battle.RestoreRuin(key, new DefenceRuin(type, rotation, owner, ChunkDelta.FootprintAt(chunkX, chunkY, key, width, height), floors, furnace));
        }
    }

    private static void ReadMarks(ref ChunkReader reader, BattleTraces battle, ulong currentTick)
    {
        int count = reader.UInt16();
        for (int i = 0; i < count; i++)
        {
            int key = reader.TileIndex();
            ulong owner = reader.UInt64();
            Guid character = reader.Guid();
            byte flags = reader.Byte();
            uint left = reader.UInt32();
            battle.RestoreMark(key, new DefenceMark(
                owner,
                character,
                (flags & 1) != 0,
                (flags & 2) != 0,
                left > 0U ? currentTick + left : 0UL));
        }
    }
}
