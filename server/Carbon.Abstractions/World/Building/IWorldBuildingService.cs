// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Contracts.Maps.Building;

namespace Carbon.Abstractions.World.Building;

/// <summary>What a player asks of the structures of the world.</summary>
public interface IWorldBuildingService
{
    /// <summary>
    /// Queues placing a construction blueprint anchored on the tile. Materials are taken from the player's inventory
    /// and construction work advances each tick while the player stays in reach (<c>docs/world/building.md</c>). Completes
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
}
