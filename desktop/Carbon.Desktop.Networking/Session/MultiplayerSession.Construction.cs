// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Generators;
using Carbon.Desktop.Networking.World;

namespace Carbon.Desktop.Networking.Session;

public sealed partial class MultiplayerSession
{
    /// <inheritdoc/>
    public float BuildReachTiles => _gameData.Structures.Current?.Rules.PlacementReachTiles ?? 0f;

    /// <inheritdoc/>
    public StructureCatalog? StructureDefinitions => _gameData.Structures.Current;

    internal ProceduralWorldGenerator CreateWorldGenerator(ulong seed) => _zone.CreateWorldGenerator(seed);

    /// <inheritdoc/>
    public ProceduralWorldGenerator? TryCreateWorldGenerator(ulong seed) => _zone.TryCreateWorldGenerator(seed);

    internal IWorldGenerator CreateZoneGenerator(string generatorKind, ulong seed, float frequency, float tileSize) =>
        _zone.CreateZoneGenerator(generatorKind, seed, frequency, tileSize);

    /// <inheritdoc/>
    public void CopyConstructionMarkers(List<ConstructionMarker> destination) => _building.CopyConstructionMarkers(destination);

    /// <inheritdoc/>
    public BuildOutcomeCode PreviewPlacement(int tileX, int tileY, StructureKind type, StructureRotation rotation, out int width, out int height) =>
        _building.PreviewPlacement(tileX, tileY, type, rotation, out width, out height);

    /// <inheritdoc/>
    public byte LocalPlayerCosinessLevel => _building.CosinessLevel;

    /// <inheritdoc/>
    public bool TryDemolishStructure(Vector2 aimWorldPosition, out (int ChunkX, int ChunkY) modifiedChunk) =>
        _building.TryDemolishStructure(aimWorldPosition, out modifiedChunk);

    /// <inheritdoc/>
    public bool TryPlaceStructure(int tileX, int tileY, StructureKind structureType, StructureRotation rotation = StructureRotation.North) =>
        _building.TryPlaceStructure(tileX, tileY, structureType, rotation);

    /// <inheritdoc/>
    public bool TryPlaceStructureBatch(ReadOnlySpan<(int X, int Y)> tiles, StructureKind structureType, StructureRotation rotation = StructureRotation.North) =>
        _building.TryPlaceStructureBatch(tiles, structureType, rotation);

    /// <inheritdoc/>
    public bool TryToggleDoor(int tileX, int tileY) => _building.TryToggleDoor(tileX, tileY);

    /// <inheritdoc/>
    public bool TryRepairStructure(int tileX, int tileY) => _building.TryRepairStructure(tileX, tileY);

    /// <inheritdoc/>
    public bool TryUninstallStructure(int tileX, int tileY) => _building.TryUninstallStructure(tileX, tileY);

    /// <inheritdoc/>
    public bool TryToggleNoRoof(int tileX, int tileY, bool noRoof) => _building.TryToggleNoRoof(tileX, tileY, noRoof);

    /// <inheritdoc/>
    public bool TryUpdateBuildPermission(string targetCharacterName, bool allow) => _building.TryUpdateBuildPermission(targetCharacterName, allow);

    internal static bool IsPlacementInReach(Vector2 playerPos, Vector2 aimWorldPosition, float tileSize, float reachTiles) =>
        BuildingSession.IsPlacementInReach(playerPos, aimWorldPosition, tileSize, reachTiles);

    void IWorldInboxSink.ApplyConstructionMarker(ConstructionMarker marker) => _building.ApplyConstructionMarker(marker);

    void IWorldInboxSink.OnChunkDeltaImportedLocked(Carbon.Maps.Streaming.ChunkDelta delta) => _building.OnChunkDeltaImportedLocked(delta);

    void IWorldInboxSink.ApplyMapPropChanged(int tileX, int tileY, float durability, bool isDestroyed, Carbon.Maps.Props.Growth.TreeGrowthStage stage) =>
        _zone.ApplyMapPropChanged(tileX, tileY, durability, isDestroyed, stage);

    void IWorldInboxSink.ApplyMapStructureChanged(int tileX, int tileY, byte structureType, byte doorState, bool isDamaged) =>
        _zone.ApplyMapStructureChanged(tileX, tileY, structureType, doorState, isDamaged);
}
