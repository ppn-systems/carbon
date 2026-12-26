// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Networking.Session;

public sealed partial class MultiplayerSession
{
    /// <inheritdoc/>
    public float BuildReachTiles => _gameData.Structures.Current?.Rules.PlacementReachTiles ?? 0f;

    /// <inheritdoc/>
    public StructureCatalog? StructureDefinitions => _gameData.Structures.Current;

    /// <inheritdoc/>
    public void CopyConstructionMarkers(List<ConstructionMarker> destination) => _construction.CopyConstructionMarkers(destination);

    /// <inheritdoc/>
    public BuildOutcomeCode PreviewPlacement(int tileX, int tileY, StructureKind type, StructureRotation rotation, out int width, out int height) =>
        _construction.PreviewPlacement(tileX, tileY, type, rotation, out width, out height);

    /// <inheritdoc/>
    public byte LocalPlayerCosinessLevel => _comfort.Level;

    /// <inheritdoc/>
    public IBuildingRequests Building => _buildingRequests;

    void IWorldInboxSink.ApplyConstructionMarker(ConstructionMarker marker) => _construction.ApplyConstructionMarker(marker);

    void IWorldInboxSink.OnChunkDeltaImportedLocked(Carbon.Maps.Streaming.ChunkDelta delta) => _construction.OnChunkDeltaImportedLocked(delta);

    void IWorldInboxSink.ImportRefreshedChunkLocked(Carbon.Maps.Streaming.ChunkDelta delta)
    {
        _zone.ImportRefreshedChunk(delta);
        _construction.OnChunkDeltaImportedLocked(delta);
    }

    void IWorldInboxSink.ApplyMapPropChanged(int tileX, int tileY, float durability, bool isDestroyed, Carbon.Maps.Props.Growth.TreeGrowthStage stage) =>
        _zone.ApplyMapPropChanged(tileX, tileY, durability, isDestroyed, stage);

    void IWorldInboxSink.ApplyMapStructureChanged(int tileX, int tileY, byte structureType, byte doorState, bool isDamaged, bool noRoof) =>
        _zone.ApplyMapStructureChanged(tileX, tileY, structureType, doorState, isDamaged, noRoof);
}
