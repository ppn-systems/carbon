// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Common.Worlds;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Maps.Streaming;
using Carbon.Maps.Props.Growth;

namespace Carbon.Desktop.Networking.Session;

/// <summary>
/// Allocation-free tagged value union queued on <c>_worldInbox</c> from network threads and drained on the main thread.
/// </summary>
internal readonly struct WorldInboxEvent
{
    public WorldInboxEventKind Kind { get; init; }

    public Vector2 RejoinPosition { get; init; }

    public ulong WorldSeed { get; init; }

    public float Frequency { get; init; }

    public ChunkDelta? Delta { get; init; }

    public int TileX { get; init; }

    public int TileY { get; init; }

    public float Durability { get; init; }

    public bool IsDestroyed { get; init; }

    public TreeGrowthStage GrowthStage { get; init; }

    public byte StructureType { get; init; }

    public byte DoorState { get; init; }

    public bool IsDamaged { get; init; }

    public bool NoRoof { get; init; }

    /// <summary>Gets whether the delta answers a structure push, so only what it changed is baked again.</summary>
    public bool IsStructureRefresh { get; init; }

    public int WorldGeneration { get; init; }

    public ConstructionMarker Marker { get; init; }

    public string? WorldId { get; init; }

    public WorldKind WorldKind { get; init; }

    public string? GeneratorKind { get; init; }

    public ulong PlayerNetworkId { get; init; }

    public ulong ServerTick { get; init; }

    public static WorldInboxEvent ForZoneTransfer(
        ulong playerNetworkId,
        string worldId,
        WorldKind worldKind,
        string generatorKind,
        ulong worldSeed,
        float frequency,
        Vector2 position,
        ulong serverTick = 0UL,
        int worldGeneration = 0) =>
        new()
        {
            Kind = WorldInboxEventKind.ZoneTransfer,
            PlayerNetworkId = playerNetworkId,
            WorldId = worldId,
            WorldKind = worldKind,
            GeneratorKind = generatorKind,
            WorldSeed = worldSeed,
            Frequency = frequency,
            RejoinPosition = position,
            ServerTick = serverTick,
            WorldGeneration = worldGeneration,
        };

    public static WorldInboxEvent ForRejoin(
        Vector2 rejoinPosition,
        ulong worldSeed,
        float frequency,
        string worldId,
        WorldKind worldKind,
        string generatorKind) =>
        new()
        {
            Kind = WorldInboxEventKind.RebuildForRejoin,
            WorldId = worldId,
            WorldKind = worldKind,
            GeneratorKind = generatorKind,
            RejoinPosition = rejoinPosition,
            WorldSeed = worldSeed,
            Frequency = frequency,
        };

    public static WorldInboxEvent ForChunkDelta(int chunkX, int chunkY, ChunkDelta delta, int worldGeneration = 0, bool isStructureRefresh = false) =>
        new()
        {
            Kind = WorldInboxEventKind.ImportChunkDelta,
            TileX = chunkX,
            TileY = chunkY,
            Delta = delta,
            WorldGeneration = worldGeneration,
            IsStructureRefresh = isStructureRefresh,
        };

    /// <summary>The server has answered for a chunk; queued after whatever delta the answer carried.</summary>
    public static WorldInboxEvent ForChunkAnswered(int chunkX, int chunkY, int worldGeneration = 0) =>
        new() { Kind = WorldInboxEventKind.ChunkAnswered, TileX = chunkX, TileY = chunkY, WorldGeneration = worldGeneration };

    public static WorldInboxEvent ForPropChanged(int tileX, int tileY, float durability, bool isDestroyed, TreeGrowthStage growthStage) =>
        new()
        {
            Kind = WorldInboxEventKind.MapPropChanged,
            TileX = tileX,
            TileY = tileY,
            Durability = durability,
            IsDestroyed = isDestroyed,
            GrowthStage = growthStage,
        };

    public static WorldInboxEvent ForStructureChanged(int tileX, int tileY, byte structureType, byte doorState, bool isDamaged = false, bool noRoof = false) =>
        new()
        {
            Kind = WorldInboxEventKind.MapStructureChanged,
            TileX = tileX,
            TileY = tileY,
            StructureType = structureType,
            DoorState = doorState,
            IsDamaged = isDamaged,
            NoRoof = noRoof,
        };

    public static WorldInboxEvent ForConstructionMarker(ConstructionMarker marker) =>
        new()
        {
            Kind = WorldInboxEventKind.ConstructionMarker,
            Marker = marker,
        };
}
