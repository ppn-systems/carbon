// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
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

    OpStatus TrySetResting(ulong connectionId, bool rest);

    OpStatus TryAllocateCharacterPoint(ulong connectionId, PointAllocationKind kind, ushort targetId, ushort amount);

    OpStatus TrySkillTraining(ulong connectionId, ulong npcNetworkId, ushort skillId, Carbon.Contracts.Entities.SkillTrainingOp operation);

    OpStatus TryEquipSkillSlot(ulong connectionId, byte slotIndex, ushort skillId);

    OpStatus TryRespawn(ulong connectionId, Carbon.Contracts.Entities.RespawnMode mode = Carbon.Contracts.Entities.RespawnMode.Sanctuary);

    /// <summary>Consumes one attribute-reset consumable from the backpack and refunds 100% of spent Potential (ADR-081).</summary>
    OpStatus TryCharacterRespec(ulong connectionId);

    /// <summary>Accepts, gives up or claims a bounty contract of <paramref name="dayNumber"/> (ADR-077).</summary>
    OpStatus TryBountyAction(ulong connectionId, BountyActionKind action, byte slotIndex, int tileX, int tileY, int dayNumber);

    OpStatus TryRenameWaystone(ulong connectionId, int tileX, int tileY, string name);

}
