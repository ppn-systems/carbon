// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming.Changes;

namespace Carbon.Maps.Streaming.Stored;

/// <summary>The stored construction sites, with what was delivered to each.</summary>
internal static class SiteSection
{
    private const int EntrySize = 2 + 1 + 1 + 1 + 1 + 1 + 8 + 4 + 1;
    private const byte ReplacementBit = 0x80;

    public static int SizeOf(BuildingChanges buildings)
    {
        int size = 2;
        foreach (ConstructionSite site in buildings.SiteEntries.Values)
        {
            size += EntrySize + (site.CostEntryCount * 4);
        }

        return size;
    }

    public static void Write(ref ChunkWriter writer, BuildingChanges buildings)
    {
        using RentedKeys<int> keys = SortedKeys.Of(buildings.SiteEntries);
        writer.UInt16((ushort)keys.Span.Length);
        foreach (int key in keys.Span)
        {
            ConstructionSite site = buildings.SiteEntries[key];
            writer.UInt16((ushort)key);
            writer.Byte((byte)site.Type);
            writer.Byte((byte)site.Rotation);
            writer.Byte((byte)((byte)site.Stage | (site.IsReplacement ? ReplacementBit : 0)));
            writer.Byte((byte)site.Width);
            writer.Byte((byte)site.Height);
            writer.UInt64(site.OwnerId);
            writer.Single(site.WorkDone);
            writer.Byte((byte)site.CostEntryCount);
            for (int i = 0; i < site.CostEntryCount; i++)
            {
                writer.Int32(site.GetDelivered(i));
            }
        }
    }

    public static void Read(ref ChunkReader reader, BuildingChanges buildings)
    {
        int count = reader.UInt16();
        for (int i = 0; i < count; i++)
        {
            int key = reader.TileIndex();
            StructureKind type = (StructureKind)reader.Byte();
            StructureRotation rotation = (StructureRotation)reader.Byte();
            byte rawStage = reader.Byte();
            int width = reader.Byte();
            int height = reader.Byte();
            ulong owner = reader.UInt64();
            float workDone = reader.Single();
            int costEntries = reader.Byte();
            ConstructionStage stage = (ConstructionStage)(rawStage & ~ReplacementBit);
            if (width is < 1 or > ConstructionSite.MaxFootprintSide || height is < 1 or > ConstructionSite.MaxFootprintSide ||
                stage is not (ConstructionStage.Blueprint or ConstructionStage.Frame))
            {
                throw new FormatException("Chunk delta construction site is malformed.");
            }

            ConstructionSite site = new(type, rotation, owner, width, height, costEntries)
            {
                Stage = stage,
                IsReplacement = (rawStage & ReplacementBit) != 0,
                WorkDone = workDone
            };
            for (int c = 0; c < costEntries; c++)
            {
                site.SetDelivered(c, reader.Int32());
            }

            buildings.RestoreSite(key, site);
        }
    }
}
