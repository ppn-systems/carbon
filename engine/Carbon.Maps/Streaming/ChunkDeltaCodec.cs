// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Text;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Defence;
using Carbon.Maps.Building.Furnaces;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;

namespace Carbon.Maps.Streaming;

/// <summary>
/// Deterministic binary codec for <see cref="ChunkDelta"/> persistence (ADR-073). Only the current format loads
/// (ADR-119). A structure stores what can change on its tile; the rest is read from the catalog of the world that loads it.
/// </summary>
internal static class ChunkDeltaCodec
{
    private const byte FormatVersion = 6;
    private const int HeaderSize = 1 + 2 + 4 + 4 + 4;
    private const int TileSize = 2 + 1 + 4 + 4 + 4 + 1 + 1 + 1;
    private const int PropSize = 2 + 1 + 4 + 4 + 1 + 4 + 2;
    private const int StructureSize = 2 + 1 + 1 + 1 + 4;
    private const int SiteBaseSize = 2 + 1 + 1 + 1 + 1 + 1 + 8 + 4 + 1;
    private const int RecordSize = 2 + 8 + 1 + 1 + 1 + 1 + 8;
    private const int PlantedSize = 2 + 1;
    private const int FurnaceSize = 2 + (6 * 2) + (3 * 2) + 1;
    private const int ChestSlotEntrySize = 1 + 2 + 4 + 8 + 4 + 1 + 4 + 8 + 1 + 2;
    private const int ChestHeaderSize = 2 + 1 + 8;
    private const int RuinFurnaceSize = (9 * 2) + 1;
    private const int RuinBaseSize = 2 + 1 + 1 + 8 + 1 + 1 + RuinFurnaceSize;
    private const int RuinFloorSize = 1 + 8;
    private const int MarkSize = 2 + 8 + 16 + 1 + 4;

    public static byte[] Serialize(ChunkDelta delta, ulong currentTick)
    {
        ArgumentNullException.ThrowIfNull(delta);

        int siteBytes = 0;
        foreach (ConstructionSite site in delta.Sites.Values)
        {
            siteBytes += SiteBaseSize;
            for (int i = 0; i < site.DeliveryCount; i++)
            {
                siteBytes += 1 + site.DeliveryAt(i).ItemId.Length + 4;
            }
        }

        int chestBytes = 0;
        foreach (ChestState chest in delta.RawChests.Values)
        {
            chestBytes += ChestHeaderSize + (chest.OccupiedCount * ChestSlotEntrySize);
        }

        int nameBytes = 0;
        foreach (string name in delta.RawNames.Values)
        {
            nameBytes += 3 + name.Length;
        }

        int totalSize = HeaderSize +
            2 + (delta.Tiles.Count * TileSize) +
            2 + (delta.PropStates.Count * PropSize) +
            2 + (delta.Structures.Count * StructureSize) +
            2 + siteBytes +
            2 + (delta.StructureRecords.Count * RecordSize) +
            2 + (delta.PlantedProps.Count * PlantedSize) +
            2 + (delta.NoRoofTiles.Count * 2) +
            2 + (delta.RawFurnaces.Count * FurnaceSize) +
            2 + chestBytes +
            2 + nameBytes;

        // Trailing section, written only while a battle left something behind (ADR-096 D8).
        bool hasDefence = delta.RawRuins.Count > 0 || delta.RawMarks.Count > 0;
        if (hasDefence)
        {
            totalSize += 4 + (delta.RawMarks.Count * MarkSize);
            foreach (DefenceRuin ruin in delta.RawRuins.Values)
            {
                totalSize += RuinBaseSize + (ruin.Width * ruin.Height * RuinFloorSize);
            }
        }

        byte[] buffer = new byte[totalSize];
        Span<byte> span = buffer;
        span[0] = FormatVersion;
        BinaryPrimitives.WriteUInt16LittleEndian(span[1..], delta.GeneratorVersion);
        BinaryPrimitives.WriteInt32LittleEndian(span[3..], delta.ChunkX);
        BinaryPrimitives.WriteInt32LittleEndian(span[7..], delta.ChunkY);
        BinaryPrimitives.WriteUInt32LittleEndian(span[11..], delta.Revision);

        int maxKeys = Math.Max(
            delta.RawTiles.Count,
            Math.Max(
                delta.RawPropStates.Count,
                Math.Max(
                    delta.RawStructures.Count,
                    Math.Max(
                        delta.RawSites.Count,
                        Math.Max(
                            delta.RawRecords.Count,
                            Math.Max(
                                delta.RawPlanted.Count,
                                Math.Max(delta.RawNoRoof.Count, Math.Max(delta.RawFurnaces.Count, Math.Max(delta.RawChests.Count, delta.RawNames.Count)))))))));
        int[]? keyBuffer = maxKeys > 0 ? ArrayPool<int>.Shared.Rent(maxKeys) : null;
        try
        {
            int o = HeaderSize;
            o = WriteTiles(delta, span, o, keyBuffer);
            o = WritePropStates(delta, currentTick, span, o, keyBuffer);
            o = WriteStructures(delta, span, o, keyBuffer);
            o = WriteSites(delta, span, o, keyBuffer);
            o = WriteRecords(delta, span, o, keyBuffer);
            o = WritePlanted(delta, span, o, keyBuffer);
            o = WriteNoRoof(delta, span, o, keyBuffer);
            o = WriteFurnaces(delta, span, o, keyBuffer);
            o = WriteChests(delta, span, o, keyBuffer);
            o = WriteNames(delta, span, o, keyBuffer);
            if (hasDefence)
            {
                WriteDefence(delta, currentTick, span[o..]);
            }

            return buffer;
        }
        finally
        {
            if (keyBuffer is not null)
            {
                ArrayPool<int>.Shared.Return(keyBuffer);
            }
        }
    }

    public static ChunkDelta Deserialize(ReadOnlySpan<byte> data, ulong currentTick, StructureCatalog structures)
    {
        ArgumentNullException.ThrowIfNull(structures);
        if (data.Length < HeaderSize + 4 || data[0] != FormatVersion)
        {
            throw new FormatException(data.Length > 0 && data[0] != FormatVersion
                ? $"Chunk delta format {data[0]} is not supported (expected {FormatVersion})."
                : "Unknown or truncated chunk delta.");
        }

        ushort generatorVersion = BinaryPrimitives.ReadUInt16LittleEndian(data[1..]);
        int chunkX = BinaryPrimitives.ReadInt32LittleEndian(data[3..]);
        int chunkY = BinaryPrimitives.ReadInt32LittleEndian(data[7..]);
        uint revision = BinaryPrimitives.ReadUInt32LittleEndian(data[11..]);
        ChunkDelta delta = ChunkDelta.CreateDeserialized(chunkX, chunkY, generatorVersion);

        int o = HeaderSize;
        o = ReadTiles(delta, data, o);
        o = ReadPropStates(delta, data, o, currentTick);
        o = ReadStructures(delta, data, o, structures);
        o = ReadSites(delta, data, o);
        o = ReadRecords(delta, data, o);
        o = ReadPlanted(delta, data, o);
        o = ReadNoRoof(delta, data, o);
        o = ReadFurnaces(delta, data, o);
        o = ReadChests(delta, data, o);
        o = ReadNames(delta, data, o);
        if (o < data.Length)
        {
            ReadDefence(delta, data, o, currentTick);
        }

        delta.DropLeftOutRecords();
        delta.RestoreRevision(revision);
        return delta;
    }

    private static int WriteTiles(ChunkDelta delta, Span<byte> span, int o, int[]? keyBuffer)
    {
        ReadOnlySpan<int> keys = CollectSortedKeys(delta.RawTiles, keyBuffer);
        BinaryPrimitives.WriteUInt16LittleEndian(span[o..], (ushort)keys.Length);
        o += 2;
        foreach (int key in keys)
        {
            MapTile t = delta.RawTiles[key];
            BinaryPrimitives.WriteUInt16LittleEndian(span[o..], (ushort)key);
            span[o + 2] = (byte)t.Biome;
            BinaryPrimitives.WriteSingleLittleEndian(span[(o + 3)..], t.Elevation);
            BinaryPrimitives.WriteSingleLittleEndian(span[(o + 7)..], t.Temperature);
            BinaryPrimitives.WriteSingleLittleEndian(span[(o + 11)..], t.Moisture);
            span[o + 15] = t.IsSolid ? (byte)1 : (byte)0;
            span[o + 16] = t.Variant;
            span[o + 17] = t.HeightLevel;
            o += TileSize;
        }

        return o;
    }

    private static int WritePropStates(ChunkDelta delta, ulong currentTick, Span<byte> span, int o, int[]? keyBuffer)
    {
        ReadOnlySpan<int> keys = CollectSortedKeys(delta.RawPropStates, keyBuffer);
        BinaryPrimitives.WriteUInt16LittleEndian(span[o..], (ushort)keys.Length);
        o += 2;
        foreach (int key in keys)
        {
            PropDestructibility p = delta.RawPropStates[key];
            BinaryPrimitives.WriteUInt16LittleEndian(span[o..], (ushort)key);
            span[o + 2] = (byte)((p.IsDestructible ? 1 : 0) | (p.IsDestroyed ? 2 : 0));
            BinaryPrimitives.WriteSingleLittleEndian(span[(o + 3)..], p.MaxDurability);
            BinaryPrimitives.WriteSingleLittleEndian(span[(o + 7)..], p.CurrentDurability);
            span[o + 11] = p.HarvestTier;
            uint ticksLeft = 0U;
            if (delta.TryGetRespawnTickByIndex(key, out ulong respawnAt))
            {
                // At least 1: a respawn that is due but not yet processed must not turn permanent on reload.
                ulong left = respawnAt > currentTick ? respawnAt - currentTick : 1UL;
                ticksLeft = (uint)Math.Min(left, uint.MaxValue);
            }

            BinaryPrimitives.WriteUInt32LittleEndian(span[(o + 12)..], ticksLeft);
            TreeGrowth growth = delta.GrowthAt(key);
            span[o + 16] = (byte)growth.Stage;
            span[o + 17] = (byte)growth.Type;
            o += PropSize;
        }

        return o;
    }

    private static int WriteStructures(ChunkDelta delta, Span<byte> span, int o, int[]? keyBuffer)
    {
        ReadOnlySpan<int> keys = CollectSortedKeys(delta.RawStructures, keyBuffer);
        BinaryPrimitives.WriteUInt16LittleEndian(span[o..], (ushort)keys.Length);
        o += 2;
        foreach (int key in keys)
        {
            StructureTile s = delta.RawStructures[key];
            BinaryPrimitives.WriteUInt16LittleEndian(span[o..], (ushort)key);
            span[o + 2] = (byte)s.Type;
            span[o + 3] = (byte)(
                (s.Destructibility.IsDestroyed ? 1 : 0) |
                (s.DoorState == DoorState.Open ? 2 : 0) |
                (s.DoorState == DoorState.HoldOpen ? 4 : 0));
            span[o + 4] = (byte)s.Connectivity;
            BinaryPrimitives.WriteSingleLittleEndian(span[(o + 5)..], s.Destructibility.CurrentDurability);
            o += StructureSize;
        }

        return o;
    }

    private static int WriteSites(ChunkDelta delta, Span<byte> span, int o, int[]? keyBuffer)
    {
        ReadOnlySpan<int> keys = CollectSortedKeys(delta.RawSites, keyBuffer);
        BinaryPrimitives.WriteUInt16LittleEndian(span[o..], (ushort)keys.Length);
        o += 2;
        foreach (int key in keys)
        {
            ConstructionSite site = delta.RawSites[key];
            BinaryPrimitives.WriteUInt16LittleEndian(span[o..], (ushort)key);
            span[o + 2] = (byte)site.Type;
            span[o + 3] = (byte)site.Rotation;
            span[o + 4] = (byte)((byte)site.Stage | (site.IsReplacement ? 0x80 : 0));
            span[o + 5] = (byte)site.Width;
            span[o + 6] = (byte)site.Height;
            BinaryPrimitives.WriteUInt64LittleEndian(span[(o + 7)..], site.OwnerId);
            BinaryPrimitives.WriteSingleLittleEndian(span[(o + 15)..], site.WorkDone);
            span[o + 19] = (byte)site.DeliveryCount;
            o += SiteBaseSize;
            for (int i = 0; i < site.DeliveryCount; i++)
            {
                MaterialCost delivery = site.DeliveryAt(i);
                span[o] = (byte)delivery.ItemId.Length;
                _ = Encoding.ASCII.GetBytes(delivery.ItemId, span[(o + 1)..]);
                o += 1 + delivery.ItemId.Length;
                BinaryPrimitives.WriteInt32LittleEndian(span[o..], delivery.Quantity);
                o += 4;
            }
        }

        return o;
    }

    private static int WriteRecords(ChunkDelta delta, Span<byte> span, int o, int[]? keyBuffer)
    {
        ReadOnlySpan<int> keys = CollectSortedKeys(delta.RawRecords, keyBuffer);
        BinaryPrimitives.WriteUInt16LittleEndian(span[o..], (ushort)keys.Length);
        o += 2;
        foreach (int key in keys)
        {
            StructureRecord r = delta.RawRecords[key];
            BinaryPrimitives.WriteUInt16LittleEndian(span[o..], (ushort)key);
            BinaryPrimitives.WriteUInt64LittleEndian(span[(o + 2)..], r.OwnerId);
            span[o + 10] = r.AnchorOffsetX;
            span[o + 11] = r.AnchorOffsetY;
            span[o + 12] = (byte)r.Rotation;
            span[o + 13] = (byte)r.FloorBeneath;
            BinaryPrimitives.WriteUInt64LittleEndian(span[(o + 14)..], r.FloorOwnerId);
            o += RecordSize;
        }

        return o;
    }

    private static int WritePlanted(ChunkDelta delta, Span<byte> span, int o, int[]? keyBuffer)
    {
        ReadOnlySpan<int> keys = CollectSortedKeys(delta.RawPlanted, keyBuffer);
        BinaryPrimitives.WriteUInt16LittleEndian(span[o..], (ushort)keys.Length);
        o += 2;
        foreach (int key in keys)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(span[o..], (ushort)key);
            span[o + 2] = (byte)delta.RawPlanted[key];
            o += PlantedSize;
        }

        return o;
    }

    private static int WriteNoRoof(ChunkDelta delta, Span<byte> span, int o, int[]? keyBuffer)
    {
        ReadOnlySpan<int> keys = CollectSortedKeys(delta.RawNoRoof, keyBuffer);
        BinaryPrimitives.WriteUInt16LittleEndian(span[o..], (ushort)keys.Length);
        o += 2;
        foreach (int key in keys)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(span[o..], (ushort)key);
            o += 2;
        }

        return o;
    }

    private static int WriteNames(ChunkDelta delta, Span<byte> span, int o, int[]? keyBuffer)
    {
        ReadOnlySpan<int> keys = CollectSortedKeys(delta.RawNames, keyBuffer);
        BinaryPrimitives.WriteUInt16LittleEndian(span[o..], (ushort)keys.Length);
        o += 2;
        foreach (int key in keys)
        {
            string name = delta.RawNames[key];
            BinaryPrimitives.WriteUInt16LittleEndian(span[o..], (ushort)key);
            span[o + 2] = (byte)name.Length;
            _ = Encoding.ASCII.GetBytes(name, span[(o + 3)..]);
            o += 3 + name.Length;
        }

        return o;
    }

    private static int ReadNames(ChunkDelta delta, ReadOnlySpan<byte> data, int o)
    {
        Require(data, o + 2);
        int names = BinaryPrimitives.ReadUInt16LittleEndian(data[o..]);
        o += 2;
        for (int i = 0; i < names; i++)
        {
            Require(data, o + 3);
            int key = ReadIndex(data[o..]);
            int length = data[o + 2];
            o += 3;
            if (length > ChunkDelta.MaxStructureNameLength)
            {
                throw new FormatException("Chunk delta structure name is too long.");
            }

            Require(data, o + length);
            delta.RawNames[key] = Encoding.ASCII.GetString(data.Slice(o, length));
            o += length;
        }

        return o;
    }

    private static void WriteDefence(ChunkDelta delta, ulong currentTick, Span<byte> span)
    {
        // Ordered by tile so equal deltas give equal bytes; battles are rare, so sorting into new arrays is fine here.
        int[] keys = [.. delta.RawRuins.Keys];
        Array.Sort(keys);
        BinaryPrimitives.WriteUInt16LittleEndian(span, (ushort)keys.Length);
        int o = 2;
        foreach (int key in keys)
        {
            DefenceRuin ruin = delta.RawRuins[key];
            BinaryPrimitives.WriteUInt16LittleEndian(span[o..], (ushort)key);
            span[o + 2] = (byte)ruin.Type;
            span[o + 3] = (byte)ruin.Rotation;
            BinaryPrimitives.WriteUInt64LittleEndian(span[(o + 4)..], ruin.OwnerId);
            span[o + 12] = (byte)ruin.Width;
            span[o + 13] = (byte)ruin.Height;
            WriteRuinFurnace(ruin.Furnace, span[(o + 14)..]);
            o += RuinBaseSize;
            for (int i = 0; i < ruin.Width * ruin.Height; i++)
            {
                span[o] = (byte)ruin.Floors[i].Type;
                BinaryPrimitives.WriteUInt64LittleEndian(span[(o + 1)..], ruin.Floors[i].OwnerId);
                o += RuinFloorSize;
            }
        }

        (int Index, ulong OwnerId)[] markKeys = [.. delta.RawMarks.Keys];
        Array.Sort(markKeys);
        BinaryPrimitives.WriteUInt16LittleEndian(span[o..], (ushort)markKeys.Length);
        o += 2;
        foreach ((int Index, ulong OwnerId) markKey in markKeys)
        {
            DefenceMark mark = delta.RawMarks[markKey];
            BinaryPrimitives.WriteUInt16LittleEndian(span[o..], (ushort)markKey.Index);
            BinaryPrimitives.WriteUInt64LittleEndian(span[(o + 2)..], mark.OwnerId);
            _ = mark.CharacterId.TryWriteBytes(span[(o + 10)..]);
            span[o + 26] = (byte)((mark.IsActive ? 1 : 0) | (mark.IsHornOwed ? 2 : 0));
            ulong left = mark.CooldownUntilTick > currentTick ? mark.CooldownUntilTick - currentTick : 0UL;
            BinaryPrimitives.WriteUInt32LittleEndian(span[(o + 27)..], (uint)Math.Min(left, uint.MaxValue));
            o += MarkSize;
        }
    }

    private static void WriteRuinFurnace(in FurnaceState f, Span<byte> span)
    {
        BinaryPrimitives.WriteUInt16LittleEndian(span, f.InputItemId);
        BinaryPrimitives.WriteUInt16LittleEndian(span[2..], f.InputCount);
        BinaryPrimitives.WriteUInt16LittleEndian(span[4..], f.FuelItemId);
        BinaryPrimitives.WriteUInt16LittleEndian(span[6..], f.FuelCount);
        BinaryPrimitives.WriteUInt16LittleEndian(span[8..], f.OutputItemId);
        BinaryPrimitives.WriteUInt16LittleEndian(span[10..], f.OutputCount);
        BinaryPrimitives.WriteUInt16LittleEndian(span[12..], f.FuelCharge);
        BinaryPrimitives.WriteUInt16LittleEndian(span[14..], f.FuelChargeMax);
        BinaryPrimitives.WriteUInt16LittleEndian(span[16..], f.ProgressTicks);
        span[18] = f.IsSmelting ? (byte)1 : (byte)0;
    }

    private static FurnaceState ReadRuinFurnace(ReadOnlySpan<byte> e) => new()
    {
        InputItemId = BinaryPrimitives.ReadUInt16LittleEndian(e),
        InputCount = BinaryPrimitives.ReadUInt16LittleEndian(e[2..]),
        FuelItemId = BinaryPrimitives.ReadUInt16LittleEndian(e[4..]),
        FuelCount = BinaryPrimitives.ReadUInt16LittleEndian(e[6..]),
        OutputItemId = BinaryPrimitives.ReadUInt16LittleEndian(e[8..]),
        OutputCount = BinaryPrimitives.ReadUInt16LittleEndian(e[10..]),
        FuelCharge = BinaryPrimitives.ReadUInt16LittleEndian(e[12..]),
        FuelChargeMax = BinaryPrimitives.ReadUInt16LittleEndian(e[14..]),
        ProgressTicks = BinaryPrimitives.ReadUInt16LittleEndian(e[16..]),
        IsSmelting = e[18] != 0,
    };

    private static void ReadDefence(ChunkDelta delta, ReadOnlySpan<byte> data, int o, ulong currentTick)
    {
        Require(data, o + 2);
        int ruins = BinaryPrimitives.ReadUInt16LittleEndian(data[o..]);
        o += 2;
        for (int i = 0; i < ruins; i++)
        {
            Require(data, o + RuinBaseSize);
            int key = ReadIndex(data[o..]);
            int width = data[o + 12];
            int height = data[o + 13];
            if (width is < 1 or > ConstructionSite.MaxFootprintSide || height is < 1 or > ConstructionSite.MaxFootprintSide)
            {
                throw new FormatException("Chunk delta ruin is malformed.");
            }

            Require(data, o + RuinBaseSize + (width * height * RuinFloorSize));
            CoveredFloor[] floors = new CoveredFloor[width * height];
            for (int f = 0; f < floors.Length; f++)
            {
                int at = o + RuinBaseSize + (f * RuinFloorSize);
                floors[f] = new CoveredFloor((StructureKind)data[at], BinaryPrimitives.ReadUInt64LittleEndian(data[(at + 1)..]));
            }

            delta.RawRuins[key] = new DefenceRuin(
                (StructureKind)data[o + 2],
                (StructureRotation)data[o + 3],
                BinaryPrimitives.ReadUInt64LittleEndian(data[(o + 4)..]),
                width,
                height,
                floors,
                ReadRuinFurnace(data[(o + 14)..]));
            o += RuinBaseSize + (floors.Length * RuinFloorSize);
        }

        Require(data, o + 2);
        int marks = BinaryPrimitives.ReadUInt16LittleEndian(data[o..]);
        o += 2;
        Require(data, o + (marks * MarkSize));
        for (int i = 0; i < marks; i++, o += MarkSize)
        {
            int key = ReadIndex(data[o..]);
            uint left = BinaryPrimitives.ReadUInt32LittleEndian(data[(o + 27)..]);
            ulong owner = BinaryPrimitives.ReadUInt64LittleEndian(data[(o + 2)..]);
            delta.RawMarks[(key, owner)] = new DefenceMark(
                owner,
                new Guid(data.Slice(o + 10, 16)),
                (data[o + 26] & 1) != 0,
                (data[o + 26] & 2) != 0,
                left > 0U ? currentTick + left : 0UL);
        }
    }

    private static int WriteFurnaces(ChunkDelta delta, Span<byte> span, int o, int[]? keyBuffer)
    {
        ReadOnlySpan<int> keys = CollectSortedKeys(delta.RawFurnaces, keyBuffer);
        BinaryPrimitives.WriteUInt16LittleEndian(span[o..], (ushort)keys.Length);
        o += 2;
        foreach (int key in keys)
        {
            FurnaceState f = delta.RawFurnaces[key];
            BinaryPrimitives.WriteUInt16LittleEndian(span[o..], (ushort)key);
            BinaryPrimitives.WriteUInt16LittleEndian(span[(o + 2)..], f.InputItemId);
            BinaryPrimitives.WriteUInt16LittleEndian(span[(o + 4)..], f.InputCount);
            BinaryPrimitives.WriteUInt16LittleEndian(span[(o + 6)..], f.FuelItemId);
            BinaryPrimitives.WriteUInt16LittleEndian(span[(o + 8)..], f.FuelCount);
            BinaryPrimitives.WriteUInt16LittleEndian(span[(o + 10)..], f.OutputItemId);
            BinaryPrimitives.WriteUInt16LittleEndian(span[(o + 12)..], f.OutputCount);
            BinaryPrimitives.WriteUInt16LittleEndian(span[(o + 14)..], f.FuelCharge);
            BinaryPrimitives.WriteUInt16LittleEndian(span[(o + 16)..], f.FuelChargeMax);
            BinaryPrimitives.WriteUInt16LittleEndian(span[(o + 18)..], f.ProgressTicks);
            span[o + 20] = f.IsSmelting ? (byte)1 : (byte)0;
            o += FurnaceSize;
        }

        return o;
    }

    private static int ReadFurnaces(ChunkDelta delta, ReadOnlySpan<byte> data, int o)
    {
        Require(data, o + 2);
        int furnaces = BinaryPrimitives.ReadUInt16LittleEndian(data[o..]);
        o += 2;
        Require(data, o + (furnaces * FurnaceSize));
        for (int i = 0; i < furnaces; i++, o += FurnaceSize)
        {
            ReadOnlySpan<byte> e = data[o..];
            delta.RawFurnaces[ReadIndex(e)] = new FurnaceState
            {
                InputItemId = BinaryPrimitives.ReadUInt16LittleEndian(e[2..]),
                InputCount = BinaryPrimitives.ReadUInt16LittleEndian(e[4..]),
                FuelItemId = BinaryPrimitives.ReadUInt16LittleEndian(e[6..]),
                FuelCount = BinaryPrimitives.ReadUInt16LittleEndian(e[8..]),
                OutputItemId = BinaryPrimitives.ReadUInt16LittleEndian(e[10..]),
                OutputCount = BinaryPrimitives.ReadUInt16LittleEndian(e[12..]),
                FuelCharge = BinaryPrimitives.ReadUInt16LittleEndian(e[14..]),
                FuelChargeMax = BinaryPrimitives.ReadUInt16LittleEndian(e[16..]),
                ProgressTicks = BinaryPrimitives.ReadUInt16LittleEndian(e[18..]),
                IsSmelting = e[20] != 0,
            };
        }

        return o;
    }

    private static int WriteChests(ChunkDelta delta, Span<byte> span, int o, int[]? keyBuffer)
    {
        ReadOnlySpan<int> keys = CollectSortedKeys(delta.RawChests, keyBuffer);
        BinaryPrimitives.WriteUInt16LittleEndian(span[o..], (ushort)keys.Length);
        o += 2;
        foreach (int key in keys)
        {
            ChestState chest = delta.RawChests[key];
            BinaryPrimitives.WriteUInt16LittleEndian(span[o..], (ushort)key);
            span[o + 2] = (byte)chest.OccupiedCount;
            BinaryPrimitives.WriteInt64LittleEndian(span[(o + 3)..], chest.FilledAtUnixMs);
            o += ChestHeaderSize;

            ReadOnlySpan<StoredItemSlot> slots = chest.Slots;
            for (int s = 0; s < slots.Length; s++)
            {
                StoredItemSlot slot = slots[s];
                if (slot.IsEmpty)
                {
                    continue;
                }

                span[o] = (byte)s;
                BinaryPrimitives.WriteUInt16LittleEndian(span[(o + 1)..], slot.ItemId);
                BinaryPrimitives.WriteInt32LittleEndian(span[(o + 3)..], slot.Quantity);
                BinaryPrimitives.WriteUInt64LittleEndian(span[(o + 7)..], slot.InstanceId);
                BinaryPrimitives.WriteSingleLittleEndian(span[(o + 15)..], slot.Durability);
                span[o + 19] = slot.UpgradeLevel;
                BinaryPrimitives.WriteSingleLittleEndian(span[(o + 20)..], slot.FreshnessSeconds);
                BinaryPrimitives.WriteUInt64LittleEndian(span[(o + 24)..], slot.EnchantLines);
                span[o + 32] = slot.EnchantCount;
                BinaryPrimitives.WriteUInt16LittleEndian(span[(o + 33)..], slot.Sockets);
                o += ChestSlotEntrySize;
            }
        }

        return o;
    }

    private static int ReadChests(ChunkDelta delta, ReadOnlySpan<byte> data, int o)
    {
        Require(data, o + 2);
        int chests = BinaryPrimitives.ReadUInt16LittleEndian(data[o..]);
        o += 2;
        for (int i = 0; i < chests; i++)
        {
            Require(data, o + ChestHeaderSize);
            int key = ReadIndex(data[o..]);
            int occupied = data[o + 2];
            long filledAt = BinaryPrimitives.ReadInt64LittleEndian(data[(o + 3)..]);
            o += ChestHeaderSize;
            Require(data, o + (occupied * ChestSlotEntrySize));

            ChestState chest = new() { FilledAtUnixMs = filledAt };
            for (int c = 0; c < occupied; c++, o += ChestSlotEntrySize)
            {
                ReadOnlySpan<byte> e = data[o..];
                byte slotIndex = e[0];
                if (slotIndex >= ChestState.SlotCount)
                {
                    throw new FormatException("Chunk delta chest slot index out of range.");
                }

                float durability = BinaryPrimitives.ReadSingleLittleEndian(e[15..]);
                if (!float.IsFinite(durability) || durability < 0f)
                {
                    durability = 0f;
                }

                float freshness = BinaryPrimitives.ReadSingleLittleEndian(e[20..]);
                if (!float.IsFinite(freshness) || freshness < 0f)
                {
                    freshness = 0f;
                }

                chest.SetSlot(slotIndex, new StoredItemSlot(
                    BinaryPrimitives.ReadUInt16LittleEndian(e[1..]),
                    BinaryPrimitives.ReadInt32LittleEndian(e[3..]),
                    BinaryPrimitives.ReadUInt64LittleEndian(e[7..]),
                    durability,
                    e[19],
                    freshness,
                    BinaryPrimitives.ReadUInt64LittleEndian(e[24..]),
                    e[32],
                    BinaryPrimitives.ReadUInt16LittleEndian(e[33..])));
            }

            if (!chest.IsBlank)
            {
                delta.RawChests[key] = chest;
            }
        }

        return o;
    }

    private static int ReadTiles(ChunkDelta delta, ReadOnlySpan<byte> data, int o)
    {
        int tiles = BinaryPrimitives.ReadUInt16LittleEndian(data[o..]);
        o += 2;
        Require(data, o + (tiles * TileSize) + 2);
        for (int i = 0; i < tiles; i++, o += TileSize)
        {
            int key = ReadIndex(data[o..]);
            delta.RawTiles[key] = new MapTile(
                (BiomeKind)data[o + 2],
                BinaryPrimitives.ReadSingleLittleEndian(data[(o + 3)..]),
                BinaryPrimitives.ReadSingleLittleEndian(data[(o + 7)..]),
                BinaryPrimitives.ReadSingleLittleEndian(data[(o + 11)..]),
                data[o + 15] != 0,
                data[o + 16],
                data[o + 17]);
        }

        return o;
    }

    private static int ReadPropStates(ChunkDelta delta, ReadOnlySpan<byte> data, int o, ulong currentTick)
    {
        int props = BinaryPrimitives.ReadUInt16LittleEndian(data[o..]);
        o += 2;
        Require(data, o + (props * PropSize));
        for (int i = 0; i < props; i++, o += PropSize)
        {
            int key = ReadIndex(data[o..]);
            byte flags = data[o + 2];
            PropDestructibility state = new(
                (flags & 1) != 0,
                BinaryPrimitives.ReadSingleLittleEndian(data[(o + 3)..]),
                BinaryPrimitives.ReadSingleLittleEndian(data[(o + 7)..]),
                data[o + 11],
                (flags & 2) != 0);
            delta.RawPropStates[key] = state;
            TreeGrowthStage stage = (TreeGrowthStage)data[o + 16];
            if (stage is not (TreeGrowthStage.Mature or TreeGrowthStage.Stump or TreeGrowthStage.Sapling or TreeGrowthStage.Young))
            {
                throw new FormatException("Chunk delta prop growth stage is unknown.");
            }

            if (stage != TreeGrowthStage.Mature)
            {
                delta.RawPropStages[key] = new TreeGrowth(stage, (MapPropKind)data[o + 17]);
            }

            if (!state.IsDestroyed && stage == TreeGrowthStage.Mature)
            {
                continue;
            }

            if (BinaryPrimitives.ReadUInt32LittleEndian(data[(o + 12)..]) is uint ticksLeft and > 0U)
            {
                delta.RawPropRespawnTicks[key] = currentTick + ticksLeft;
            }
        }

        return o;
    }

    private static int ReadStructures(ChunkDelta delta, ReadOnlySpan<byte> data, int o, StructureCatalog catalog)
    {
        Require(data, o + 2);
        int structures = BinaryPrimitives.ReadUInt16LittleEndian(data[o..]);
        o += 2;
        Require(data, o + (structures * StructureSize));
        for (int i = 0; i < structures; i++, o += StructureSize)
        {
            int key = ReadIndex(data[o..]);
            if (!catalog.TryGet((StructureKind)data[o + 2], out StructureDefinition definition))
            {
                delta.LeaveOutStructure(key);
                continue;
            }

            byte flags = data[o + 3];
            delta.RawStructures[key] = definition.RestoreTile(
                BinaryPrimitives.ReadSingleLittleEndian(data[(o + 5)..]),
                (flags & 1) != 0,
                (flags & 4) != 0 ? DoorState.HoldOpen : (flags & 2) != 0 ? DoorState.Open : DoorState.Closed,
                (WallConnectivityMask)data[o + 4]);
        }

        return o;
    }

    private static int ReadSites(ChunkDelta delta, ReadOnlySpan<byte> data, int o)
    {
        Require(data, o + 2);
        int sites = BinaryPrimitives.ReadUInt16LittleEndian(data[o..]);
        o += 2;
        for (int i = 0; i < sites; i++)
        {
            Require(data, o + SiteBaseSize);
            int key = ReadIndex(data[o..]);
            int width = data[o + 5];
            int height = data[o + 6];
            int deliveries = data[o + 19];
            byte rawStage = data[o + 4];
            ConstructionStage stage = (ConstructionStage)(rawStage & 0x7F);
            bool isReplacement = (rawStage & 0x80) != 0;
            if (width is < 1 or > ConstructionSite.MaxFootprintSide || height is < 1 or > ConstructionSite.MaxFootprintSide ||
                stage is not (ConstructionStage.Blueprint or ConstructionStage.Frame))
            {
                throw new FormatException("Chunk delta construction site is malformed.");
            }

            ConstructionSite site = new(
                (StructureKind)data[o + 2],
                (StructureRotation)data[o + 3],
                BinaryPrimitives.ReadUInt64LittleEndian(data[(o + 7)..]),
                width,
                height)
            {
                Stage = stage,
                IsReplacement = isReplacement,
                WorkDone = BinaryPrimitives.ReadSingleLittleEndian(data[(o + 15)..])
            };
            o += SiteBaseSize;
            for (int c = 0; c < deliveries; c++)
            {
                Require(data, o + 1);
                int length = data[o];
                Require(data, o + 1 + length + 4);
                string itemId = Encoding.ASCII.GetString(data.Slice(o + 1, length));
                o += 1 + length;
                site.SetDelivered(itemId, BinaryPrimitives.ReadInt32LittleEndian(data[o..]));
                o += 4;
            }

            delta.RawSites[key] = site;
        }

        return o;
    }

    private static int ReadRecords(ChunkDelta delta, ReadOnlySpan<byte> data, int o)
    {
        Require(data, o + 2);
        int records = BinaryPrimitives.ReadUInt16LittleEndian(data[o..]);
        o += 2;
        Require(data, o + (records * RecordSize));
        for (int i = 0; i < records; i++, o += RecordSize)
        {
            int key = ReadIndex(data[o..]);
            delta.RawRecords[key] = new StructureRecord(
                BinaryPrimitives.ReadUInt64LittleEndian(data[(o + 2)..]),
                data[o + 10],
                data[o + 11],
                (StructureRotation)data[o + 12],
                (StructureKind)data[o + 13],
                BinaryPrimitives.ReadUInt64LittleEndian(data[(o + 14)..]));
        }

        return o;
    }

    private static int ReadPlanted(ChunkDelta delta, ReadOnlySpan<byte> data, int o)
    {
        Require(data, o + 2);
        int planted = BinaryPrimitives.ReadUInt16LittleEndian(data[o..]);
        o += 2;
        Require(data, o + (planted * PlantedSize));
        for (int i = 0; i < planted; i++, o += PlantedSize)
        {
            MapPropKind type = (MapPropKind)data[o + 2];
            delta.RawPlanted[ReadIndex(data[o..])] = MapProp.IsTree(type)
                ? type
                : throw new FormatException("Chunk delta planted prop is not a tree.");
        }

        return o;
    }

    private static int ReadNoRoof(ChunkDelta delta, ReadOnlySpan<byte> data, int o)
    {
        Require(data, o + 2);
        int noRoof = BinaryPrimitives.ReadUInt16LittleEndian(data[o..]);
        o += 2;
        Require(data, o + (noRoof * 2));
        for (int i = 0; i < noRoof; i++, o += 2)
        {
            _ = delta.RawNoRoof.Add(ReadIndex(data[o..]));
        }

        return o;
    }

    private static ReadOnlySpan<int> CollectSortedKeys<TValue>(Dictionary<int, TValue> source, int[]? keyBuffer)
    {
        if (source.Count == 0)
        {
            return ReadOnlySpan<int>.Empty;
        }

        int count = 0;
        foreach (int key in source.Keys)
        {
            keyBuffer![count++] = key;
        }

        Span<int> span = keyBuffer.AsSpan(0, count);
        span.Sort();
        return span;
    }

    private static ReadOnlySpan<int> CollectSortedKeys(HashSet<int> source, int[]? keyBuffer)
    {
        if (source.Count == 0)
        {
            return ReadOnlySpan<int>.Empty;
        }

        int count = 0;
        foreach (int key in source)
        {
            keyBuffer![count++] = key;
        }

        Span<int> span = keyBuffer.AsSpan(0, count);
        span.Sort();
        return span;
    }

    private static void Require(ReadOnlySpan<byte> data, int length)
    {
        if (data.Length < length)
        {
            throw new FormatException("Truncated chunk delta.");
        }
    }

    private static int ReadIndex(ReadOnlySpan<byte> data)
    {
        int key = BinaryPrimitives.ReadUInt16LittleEndian(data);
        return key < Chunk2D.Size * Chunk2D.Size ? key : throw new FormatException("Chunk delta tile index out of range.");
    }
}
