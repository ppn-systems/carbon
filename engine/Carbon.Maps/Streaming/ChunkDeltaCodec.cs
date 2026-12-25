// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming.Stored;

namespace Carbon.Maps.Streaming;

/// <summary>
/// Deterministic binary codec for <see cref="ChunkDelta"/> persistence (ADR-073): the header and the order of the
/// sections, each written and read by its own class. Only the current format loads (ADR-119).
/// </summary>
internal static class ChunkDeltaCodec
{
    private const byte FormatVersion = 7;
    private const int HeaderSize = 1 + 2 + 4 + 4 + 4;

    public static byte[] Serialize(ChunkDelta delta, ulong currentTick)
    {
        ArgumentNullException.ThrowIfNull(delta);

        int size = HeaderSize +
            PropSection.SizeOf(delta) +
            StructureSection.SizeOf(delta) +
            SiteSection.SizeOf(delta) +
            RecordSection.SizeOf(delta) +
            PlantedSection.SizeOf(delta) +
            NoRoofSection.SizeOf(delta) +
            FurnaceSection.SizeOf(delta) +
            ChestSection.SizeOf(delta) +
            NameSection.SizeOf(delta) +
            DefenceSection.SizeOf(delta);

        byte[] buffer = new byte[size];
        ChunkWriter writer = new(buffer);
        writer.Byte(FormatVersion);
        writer.UInt16(delta.GeneratorVersion);
        writer.Int32(delta.ChunkX);
        writer.Int32(delta.ChunkY);
        writer.UInt32(delta.Revision);

        PropSection.Write(ref writer, delta, currentTick);
        StructureSection.Write(ref writer, delta);
        SiteSection.Write(ref writer, delta);
        RecordSection.Write(ref writer, delta);
        PlantedSection.Write(ref writer, delta);
        NoRoofSection.Write(ref writer, delta);
        FurnaceSection.Write(ref writer, delta);
        ChestSection.Write(ref writer, delta);
        NameSection.Write(ref writer, delta);
        DefenceSection.Write(ref writer, delta, currentTick);
        return buffer;
    }

    public static ChunkDelta Deserialize(ReadOnlySpan<byte> data, ulong currentTick, StructureCatalog structures)
    {
        ArgumentNullException.ThrowIfNull(structures);
        if (data.IsEmpty)
        {
            throw new FormatException("Unknown or truncated chunk delta.");
        }

        ChunkReader reader = new(data);
        byte format = reader.Byte();
        if (format != FormatVersion)
        {
            throw new FormatException($"Chunk delta format {format} is not supported (expected {FormatVersion}).");
        }

        ushort generatorVersion = reader.UInt16();
        int chunkX = reader.Int32();
        int chunkY = reader.Int32();
        uint revision = reader.UInt32();
        ChunkDelta delta = ChunkDelta.CreateDeserialized(chunkX, chunkY, generatorVersion);

        PropSection.Read(ref reader, delta, currentTick);
        StructureSection.Read(ref reader, delta, structures);
        SiteSection.Read(ref reader, delta);
        RecordSection.Read(ref reader, delta);
        PlantedSection.Read(ref reader, delta);
        NoRoofSection.Read(ref reader, delta);
        FurnaceSection.Read(ref reader, delta);
        ChestSection.Read(ref reader, delta);
        NameSection.Read(ref reader, delta);
        if (!reader.IsAtEnd)
        {
            DefenceSection.Read(ref reader, delta, currentTick);
        }

        delta.DropLeftOutRecords();
        delta.RestoreRevision(revision);
        return delta;
    }
}
