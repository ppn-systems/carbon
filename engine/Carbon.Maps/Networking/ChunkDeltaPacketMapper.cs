// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Maps.S2C;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;
using Carbon.Maps.Props.Growth;

namespace Carbon.Maps.Networking;

/// <summary>
/// Maps server-side <see cref="ChunkDelta"/> persistence/simulation diffs to and from <see cref="MapChunkDelta"/>
/// wire packets without reflection, and supports pooled <see cref="ChunkDeltaColumns"/> staging.
/// </summary>
public static class ChunkDeltaPacketMapper
{
    /// <summary>
    /// Converts a domain <see cref="ChunkDelta"/> snapshot into a serializable <see cref="MapChunkDelta"/> packet.
    /// </summary>
    /// <param name="delta">Source chunk delta.</param>
    /// <param name="isEndOfStream">Whether this packet concludes the stream batch.</param>
    /// <returns>Populated <see cref="MapChunkDelta"/> wire DTO.</returns>
    public static MapChunkDelta ToPacket(ChunkDelta delta, bool isEndOfStream = true)
    {
        MapChunkDelta packet = new();
        PopulatePacket(delta, packet, isEndOfStream);
        return packet;
    }

    /// <summary>
    /// Populates an existing (typically pooled) <see cref="MapChunkDelta"/> packet directly from a domain
    /// <see cref="ChunkDelta"/> snapshot without allocating an intermediate DTO wrapper.
    /// </summary>
    /// <param name="delta">Source chunk delta.</param>
    /// <param name="target">Destination wire packet to populate.</param>
    /// <param name="isEndOfStream">Whether this packet concludes the stream batch.</param>
    public static void PopulatePacket(ChunkDelta delta, MapChunkDelta target, bool isEndOfStream = true) =>
        PopulatePacket(delta, target, new ChunkDeltaColumns(), isEndOfStream);

    /// <summary>
    /// Populates <paramref name="target"/> using caller-rented <see cref="ChunkDeltaColumns"/> so steady-state chunk
    /// streaming allocates no backing column arrays.
    /// </summary>
    /// <param name="delta">Source chunk delta.</param>
    /// <param name="target">Destination wire packet to populate.</param>
    /// <param name="columns">Pooled staging columns owned by the caller.</param>
    /// <param name="isEndOfStream">Whether this packet concludes the stream batch.</param>
    public static void PopulatePacket(ChunkDelta delta, MapChunkDelta target, ChunkDeltaColumns columns, bool isEndOfStream = true)
    {
        ArgumentNullException.ThrowIfNull(delta);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(columns);

        columns.PopulateFrom(delta);
        columns.ApplyTo(target, isEndOfStream);
    }

    /// <summary>
    /// Reconstructs a <see cref="ChunkDelta"/> from a received <see cref="MapChunkDelta"/> wire packet.
    /// </summary>
    /// <param name="packet">Received chunk delta packet.</param>
    /// <returns>Hydrated domain <see cref="ChunkDelta"/> ready for <see cref="ChunkWorld2D.ImportDelta"/>.</returns>
    public static ChunkDelta FromPacket(MapChunkDelta packet)
    {
        ArgumentNullException.ThrowIfNull(packet);

        ReadOnlySpan<ushort> tileIndices = packet.TileIndices.Span;
        ReadOnlySpan<byte> tileBiomes = packet.TileBiomes.Span;
        ReadOnlySpan<byte> tileHeightLevels = packet.TileHeightLevels.Span;
        ReadOnlySpan<byte> tileVariants = packet.TileVariants.Span;
        ReadOnlySpan<byte> tileTraits = packet.TileTraits.Span;

        int tileCount = tileIndices.Length;
        if (tileBiomes.Length != tileCount ||
            tileHeightLevels.Length != tileCount ||
            tileVariants.Length != tileCount ||
            tileTraits.Length != tileCount)
        {
            throw new ArgumentException("Tile array lengths in MapChunkDelta must match TileIndices.", nameof(packet));
        }

        ReadOnlySpan<ushort> propIndices = packet.PropIndices.Span;
        ReadOnlySpan<float> propDurabilities = packet.PropDurabilities.Span;
        ReadOnlySpan<bool> propDestroyed = packet.PropDestroyed.Span;
        ReadOnlySpan<byte> propGrowthStages = packet.PropGrowthStages.Span;

        int propCount = propIndices.Length;
        if (propDurabilities.Length != propCount || propDestroyed.Length != propCount || propGrowthStages.Length != propCount)
        {
            throw new ArgumentException("Prop array lengths in MapChunkDelta must match PropIndices.", nameof(packet));
        }

        ReadOnlySpan<ushort> plantedIndices = packet.PlantedIndices.Span;
        ReadOnlySpan<byte> plantedTypes = packet.PlantedTypes.Span;
        if (plantedTypes.Length != plantedIndices.Length)
        {
            throw new ArgumentException("Planted array lengths in MapChunkDelta must match PlantedIndices.", nameof(packet));
        }

        ReadOnlySpan<ushort> structIndices = packet.StructureIndices.Span;
        ReadOnlySpan<byte> structTypes = packet.StructureTypes.Span;
        ReadOnlySpan<float> structDurabilities = packet.StructureDurabilities.Span;
        ReadOnlySpan<byte> structDoorStates = packet.StructureDoorStates.Span;
        ReadOnlySpan<byte> structConnectivities = packet.StructureConnectivities.Span;

        int structCount = structIndices.Length;
        if (structTypes.Length != structCount ||
            structDurabilities.Length != structCount ||
            structDoorStates.Length != structCount ||
            structConnectivities.Length != structCount)
        {
            throw new ArgumentException("Structure array lengths in MapChunkDelta must match StructureIndices.", nameof(packet));
        }

        ReadOnlySpan<ushort> siteIndices = packet.SiteIndices.Span;
        ReadOnlySpan<byte> siteTypes = packet.SiteTypes.Span;
        ReadOnlySpan<byte> siteRotations = packet.SiteRotations.Span;
        ReadOnlySpan<byte> siteStages = packet.SiteStages.Span;
        ReadOnlySpan<byte> siteSizes = packet.SiteSizes.Span;
        ReadOnlySpan<float> siteWorkDone = packet.SiteWorkDone.Span;
        ReadOnlySpan<ulong> siteOwnerIds = packet.SiteOwnerIds.Span;

        int siteCount = siteIndices.Length;
        if (siteTypes.Length != siteCount ||
            siteRotations.Length != siteCount ||
            siteStages.Length != siteCount ||
            siteSizes.Length != siteCount ||
            siteWorkDone.Length != siteCount ||
            siteOwnerIds.Length != siteCount)
        {
            throw new ArgumentException("Site array lengths in MapChunkDelta must match SiteIndices.", nameof(packet));
        }

        ReadOnlySpan<ushort> recordIndices = packet.RecordIndices.Span;
        ReadOnlySpan<ulong> recordOwnerIds = packet.RecordOwnerIds.Span;
        ReadOnlySpan<byte> recordAnchorOffsets = packet.RecordAnchorOffsets.Span;
        ReadOnlySpan<byte> recordRotations = packet.RecordRotations.Span;
        ReadOnlySpan<byte> recordFloorsBeneath = packet.RecordFloorsBeneath.Span;

        int recordCount = recordIndices.Length;
        if (recordOwnerIds.Length != recordCount ||
            recordAnchorOffsets.Length != recordCount ||
            recordRotations.Length != recordCount ||
            recordFloorsBeneath.Length != recordCount)
        {
            throw new ArgumentException("Record array lengths in MapChunkDelta must match RecordIndices.", nameof(packet));
        }

        ChunkDelta delta = new(packet.ChunkX, packet.ChunkY);
        int maxLocalIndex = (Chunk2D.Size * Chunk2D.Size) - 1;

        for (int i = 0; i < tileCount; i++)
        {
            int idx = tileIndices[i];
            if ((uint)idx > (uint)maxLocalIndex)
            {
                continue;
            }

            int lx = idx % Chunk2D.Size;
            int ly = idx / Chunk2D.Size;
            bool isSolid = ((MapTileTraits)tileTraits[i] & MapTileTraits.Solid) != 0;
            MapTile tile = new(
                (BiomeKind)tileBiomes[i],
                Elevation: 0f,
                Temperature: 0f,
                Moisture: 0f,
                IsSolid: isSolid,
                Variant: tileVariants[i],
                HeightLevel: tileHeightLevels[i]);
            delta.SetTile(lx, ly, in tile);
        }

        for (int i = 0; i < plantedIndices.Length; i++)
        {
            int idx = plantedIndices[i];
            MapPropKind type = (MapPropKind)plantedTypes[i];
            if ((uint)idx <= (uint)maxLocalIndex && MapProp.IsTree(type))
            {
                delta.SetPlanted(idx % Chunk2D.Size, idx / Chunk2D.Size, type);
            }
        }

        for (int i = 0; i < propCount; i++)
        {
            int idx = propIndices[i];
            if ((uint)idx > (uint)maxLocalIndex)
            {
                continue;
            }

            int lx = idx % Chunk2D.Size;
            int ly = idx / Chunk2D.Size;
            float durability = MathF.Max(0f, propDurabilities[i]);
            bool destroyed = propDestroyed[i] || durability <= 0f;
            PropDestructibility state = new(
                IsDestructible: true,
                MaxDurability: MathF.Max(1f, durability),
                CurrentDurability: destroyed ? 0f : durability,
                HarvestTier: 1,
                IsDestroyed: destroyed);
            TreeGrowthStage stage = (TreeGrowthStage)propGrowthStages[i];
            if (stage is not (TreeGrowthStage.Mature or TreeGrowthStage.Stump or TreeGrowthStage.Sapling or TreeGrowthStage.Young))
            {
                stage = TreeGrowthStage.Mature;
            }

            // The client keeps no growth timers or tree types: the server replicates every stage change.
            delta.SetPropState(lx, ly, state, 0UL, new TreeGrowth(stage, MapPropKind.None));
        }

        for (int i = 0; i < structCount; i++)
        {
            int idx = structIndices[i];
            if ((uint)idx > (uint)maxLocalIndex)
            {
                continue;
            }

            int lx = idx % Chunk2D.Size;
            int ly = idx / Chunk2D.Size;
            StructureTile blueprint = BuildingGrid.CreateBlueprint((StructureKind)structTypes[i]);
            float durability = MathF.Max(0f, structDurabilities[i]);
            bool destroyed = durability <= 0f;
            PropDestructibility destructibility = new(
                blueprint.Destructibility.IsDestructible,
                blueprint.Destructibility.MaxDurability,
                destroyed ? 0f : MathF.Min(blueprint.Destructibility.MaxDurability, durability),
                blueprint.Destructibility.HarvestTier,
                destroyed);

            StructureTile structure = blueprint with
            {
                Destructibility = destructibility,
                DoorState = (DoorState)structDoorStates[i],
                Connectivity = (WallConnectivityMask)structConnectivities[i]
            };
            delta.SetStructure(lx, ly, in structure);
        }

        for (int i = 0; i < siteCount; i++)
        {
            int idx = siteIndices[i];
            int width = siteSizes[i] & 0x0F;
            int height = siteSizes[i] >> 4;
            ConstructionStage stage = (ConstructionStage)siteStages[i];
            if ((uint)idx > (uint)maxLocalIndex || width == 0 || height == 0 ||
                stage is not (ConstructionStage.Blueprint or ConstructionStage.Frame))
            {
                continue;
            }

            // Delivered quantities stay server-side; clients only render stage and progress.
            ConstructionSite site = new((StructureKind)siteTypes[i], (StructureRotation)siteRotations[i], siteOwnerIds[i], width, height, costEntries: 0)
            {
                Stage = stage,
                WorkDone = MathF.Max(0f, siteWorkDone[i])
            };
            delta.SetSite(idx % Chunk2D.Size, idx / Chunk2D.Size, site);
        }

        for (int i = 0; i < recordCount; i++)
        {
            int idx = recordIndices[i];
            if ((uint)idx > (uint)maxLocalIndex)
            {
                continue;
            }

            byte offsets = recordAnchorOffsets[i];
            StructureRecord record = new(
                recordOwnerIds[i],
                (byte)(offsets & 0x0F),
                (byte)(offsets >> 4),
                (StructureRotation)recordRotations[i],
                (StructureKind)recordFloorsBeneath[i]);
            delta.SetStructureRecord(idx % Chunk2D.Size, idx / Chunk2D.Size, record);
        }

        ReadOnlySpan<ushort> noRoofIndices = packet.NoRoofIndices.Span;
        for (int i = 0; i < noRoofIndices.Length; i++)
        {
            int idx = noRoofIndices[i];
            if ((uint)idx <= (uint)maxLocalIndex)
            {
                delta.SetNoRoof(idx % Chunk2D.Size, idx / Chunk2D.Size, noRoof: true);
            }
        }

        delta.RestoreRevision(packet.Revision);
        return delta;
    }
}
