// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps;
using System.Threading.Tasks;
using Carbon.Contracts.Maps.S2C;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Networking;

namespace Carbon.Abstractions.World;

/// <summary>
/// Role-segregated world terrain chunk delta streaming, prop harvesting, and building construction port (ISP).
/// </summary>
public interface IWorldMapService
{
    /// <summary>
    /// Populates a caller-owned (typically pooled) <see cref="MapChunkDelta"/> packet directly for the requested chunk
    /// when its revision exceeds <paramref name="knownRevision"/>, avoiding intermediate DTO allocation and field copying.
    /// Refuses a chunk outside the requester's reach.
    /// </summary>
    /// <param name="connectionId">The requesting connection.</param>
    /// <param name="chunkX">Chunk X.</param>
    /// <param name="chunkY">Chunk Y.</param>
    /// <param name="knownRevision">The client's cached revision of the chunk.</param>
    /// <param name="target">Destination pooled packet to populate.</param>
    /// <param name="isEndOfStream">Whether this packet concludes the stream batch.</param>
    /// <param name="columns">Optional caller-rented staging columns for zero-allocation population.</param>
    /// <returns>Whether a newer delta was populated into <paramref name="target"/>.</returns>
    bool TryPopulateChunkDeltaPacket(ulong connectionId, int chunkX, int chunkY, uint knownRevision, MapChunkDelta target, bool isEndOfStream = true, ChunkDeltaColumns? columns = null);

    /// <summary>
    /// Queues a harvest of the natural prop on the tile; completes after the next tick has processed it (ADR-017).
    /// </summary>
    ValueTask<WorldMutationOutcome> SubmitHarvestPropAsync(ulong connectionId, int tileX, int tileY);

    /// <summary>
    /// Queues placing a construction blueprint anchored on the tile. Materials are taken from the player's inventory
    /// and construction work advances each tick while the player stays in reach (<c>docs/building.md</c>). Completes
    /// after the next tick has processed it (ADR-017).
    /// </summary>
    ValueTask<WorldMutationOutcome> SubmitPlaceStructureAsync(ulong connectionId, int tileX, int tileY, StructureKind structureType, StructureRotation rotation = StructureRotation.North);

    /// <summary>
    /// Queues placing up to 32 construction blueprints of one type and rotation; accepted sites join the builder's
    /// automatic queue (ADR-046).
    /// </summary>
    ValueTask<WorldMutationOutcome> SubmitPlaceStructureBatchAsync(ulong connectionId, (int X, int Y)[] tiles, StructureKind structureType, StructureRotation rotation = StructureRotation.North);

    /// <summary>
    /// Queues cancelling the blueprint covering the tile (100% refund), or deconstructing the owned structure there
    /// (work over time, partial refund). Completes after the next tick has processed it (ADR-017).
    /// </summary>
    ValueTask<WorldMutationOutcome> SubmitDemolishStructureAsync(ulong connectionId, int tileX, int tileY);

    /// <summary>Queues starting or continuing repairs on the owned structure at the tile (ADR-046).</summary>
    ValueTask<WorldMutationOutcome> SubmitRepairStructureAsync(ulong connectionId, int tileX, int tileY);

    /// <summary>Queues uninstalling a minifiable structure at the tile, refunding its materials and kit item (ADR-046).</summary>
    ValueTask<WorldMutationOutcome> SubmitUninstallStructureAsync(ulong connectionId, int tileX, int tileY);

    /// <summary>Queues toggling the door on the tile; completes after the next tick has processed it (ADR-017).</summary>
    ValueTask<WorldMutationOutcome> SubmitToggleDoorAsync(ulong connectionId, int tileX, int tileY);

    /// <summary>Queues marking or clearing an open-sky no-roof zone on the tile (ADR-046 D1).</summary>
    ValueTask<WorldMutationOutcome> SubmitToggleNoRoofAsync(ulong connectionId, int tileX, int tileY, bool noRoof);

    /// <summary>Queues granting or revoking shared building and door access for another character by name (ADR-046 D1/D3).</summary>
    ValueTask<WorldMutationOutcome> SubmitBuildPermissionUpdateAsync(ulong connectionId, string targetCharacterName, bool allow);

    /// <summary>Attempts to board a world portal or Skyhaven balloon dock to transfer to <paramref name="targetWorldId"/> (ADR-050).</summary>
    ValueTask<WorldTransferOutcome> SubmitPortalInteractAsync(ulong connectionId, string targetWorldId, int portalTileX, int portalTileY);

    /// <summary>Plants, waters, harvests or clears a farm plot on the next tick (ADR-103).</summary>
    ValueTask<WorldMutationOutcome> SubmitFarmActionAsync(ulong connectionId, FarmActionKind action, int tileX, int tileY);

    /// <summary>
    /// Fills <paramref name="packet"/> with the plots of a chunk from index <paramref name="start"/>; false when there are
    /// none left or the chunk is out of the player's reach.
    /// </summary>
    bool TryPopulateFarmPlotSync(ulong connectionId, int chunkX, int chunkY, int start, FarmPlotSync packet);

    /// <summary>Lists the destinations of the waystone on the tile, or renames it first (ADR-126).</summary>
    ValueTask<WaystoneListOutcome> SubmitWaystoneCommandAsync(
        ulong connectionId,
        Carbon.Contracts.Maps.WaystoneCommandKind kind,
        int tileX,
        int tileY,
        string name);

    /// <summary>Starts a prayer at the shrine on the tile (ADR-126).</summary>
    ValueTask<WorldMutationOutcome> SubmitShrinePrayAsync(ulong connectionId, int tileX, int tileY);
}
