// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Maps.Streaming;
using Carbon.Maps.Props.Growth;

namespace Carbon.Desktop.Networking.Session;

/// <summary>Applies the world inbox events that <see cref="ReplicatedWorld.Drain"/> does not apply itself; every call runs under the world lock.</summary>
internal interface IWorldInboxSink
{
    /// <summary>Rebuilds or re-centres the world after a reconnect.</summary>
    void RebuildWorldForRejoin(in WorldInboxEvent evt);

    /// <summary>Reacts to a chunk delta just imported into the chunk world.</summary>
    void OnChunkDeltaImportedLocked(ChunkDelta delta);

    /// <summary>Imports the answer to a structure push and queues only the pictures its changes alter.</summary>
    void ImportRefreshedChunkLocked(ChunkDelta delta);

    /// <summary>Applies a prop change.</summary>
    void ApplyMapPropChanged(int tileX, int tileY, float durability, bool isDestroyed, TreeGrowthStage stage);

    /// <summary>Applies a structure change.</summary>
    void ApplyMapStructureChanged(int tileX, int tileY, byte structureType, byte doorState, bool isDamaged, bool noRoof);

    /// <summary>Applies a construction site marker.</summary>
    void ApplyConstructionMarker(ConstructionMarker marker);

    /// <summary>Moves the local player to another zone.</summary>
    void ApplyZoneTransfer(in WorldInboxEvent evt);
}
