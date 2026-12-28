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
    private const byte FormatVersion = 8;
    private const int HeaderSize = 1 + 2 + 4 + 4 + 4;

    public static byte[] Serialize(ChunkDelta delta, ulong currentTick)
    {
        ArgumentNullException.ThrowIfNull(delta);

        int size = HeaderSize +
            PropSection.SizeOf(delta.Props) +
            StructureSection.SizeOf(delta.Buildings) +
            SiteSection.SizeOf(delta.Buildings) +
            RecordSection.SizeOf(delta.Buildings) +
            PlantedSection.SizeOf(delta.Props) +
            RestoreSection.SizeOf(delta.Props.Restores) +
            NoRoofSection.SizeOf(delta.Buildings) +
            FallenSection.SizeOf(delta.Buildings) +
            FurnaceSection.SizeOf(delta.Contents) +
            ChestSection.SizeOf(delta.Contents) +
            NameSection.SizeOf(delta.Contents) +
            DefenceSection.SizeOf(delta.Battle);

        byte[] buffer = new byte[size];
        ChunkWriter writer = new(buffer);
        writer.Byte(FormatVersion);
        writer.UInt16(delta.GeneratorVersion);
        writer.Int32(delta.ChunkX);
        writer.Int32(delta.ChunkY);
        writer.UInt32(delta.Revision);

        PropSection.Write(ref writer, delta.Props, currentTick);
        StructureSection.Write(ref writer, delta.Buildings);
        SiteSection.Write(ref writer, delta.Buildings);
        RecordSection.Write(ref writer, delta.Buildings);
        PlantedSection.Write(ref writer, delta.Props);
        RestoreSection.Write(ref writer, delta.Props.Restores);
        NoRoofSection.Write(ref writer, delta.Buildings);
        FallenSection.Write(ref writer, delta.Buildings);
        FurnaceSection.Write(ref writer, delta.Contents);
        ChestSection.Write(ref writer, delta.Contents);
        NameSection.Write(ref writer, delta.Contents);
        DefenceSection.Write(ref writer, delta.Battle, currentTick);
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

        PropSection.Read(ref reader, delta.Props, currentTick);
        StructureSection.Read(ref reader, delta.Buildings, structures);
        SiteSection.Read(ref reader, delta.Buildings, chunkX, chunkY);
        RecordSection.Read(ref reader, delta.Buildings);
        PlantedSection.Read(ref reader, delta.Props);
        RestoreSection.Read(ref reader, delta.Props.Restores);
        NoRoofSection.Read(ref reader, delta.Buildings);
        FallenSection.Read(ref reader, delta.Buildings);
        FurnaceSection.Read(ref reader, delta.Contents);
        ChestSection.Read(ref reader, delta.Contents);
        NameSection.Read(ref reader, delta.Contents);
        if (!reader.IsAtEnd)
        {
            DefenceSection.Read(ref reader, delta.Battle, chunkX, chunkY, currentTick);
        }

        delta.Buildings.DropLeftOutRecords();
        delta.RestoreRevision(revision);
        return delta;
    }
}
