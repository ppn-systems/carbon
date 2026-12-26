// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Maps.Building.Structures;

namespace Carbon.Application.World.Commands;

/// <summary>The synchronous world mutations a tick-queued <see cref="WorldCommand"/> can run (ADR-017).</summary>
internal interface IWorldCommandTarget
{
    WorldMutationOutcome TryPlaceStructure(ulong connectionId, int tileX, int tileY, StructureKind structureType, StructureRotation rotation, bool requireBuildTool = false);

    WorldMutationOutcome TryPlaceStructureBatch(ulong connectionId, (int X, int Y)[] tiles, StructureKind structureType, StructureRotation rotation, bool requireBuildTool = false);

    WorldMutationOutcome TryDemolishStructure(ulong connectionId, int tileX, int tileY);

    WorldMutationOutcome TryRepairStructure(ulong connectionId, int tileX, int tileY);

    WorldMutationOutcome TryUninstallStructure(ulong connectionId, int tileX, int tileY);

    WorldMutationOutcome TryToggleDoor(ulong connectionId, int tileX, int tileY);

    WorldMutationOutcome TryToggleNoRoof(ulong connectionId, int tileX, int tileY, bool noRoof);

    OpStatus TryUpdateBuildPermission(ulong connectionId, string targetCharacterName, bool allow);

    /// <summary>Accepts, gives up or claims a bounty contract of <paramref name="dayNumber"/> (ADR-077).</summary>
    OpStatus TryBountyAction(ulong connectionId, BountyActionKind action, byte slotIndex, int tileX, int tileY, int dayNumber);

    OpStatus TryRenameWaystone(ulong connectionId, int tileX, int tileY, string name);

}
