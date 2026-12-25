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
    WorldMutationOutcome TryHarvestProp(ulong connectionId, int tileX, int tileY);

    WorldMutationOutcome TryPlaceStructure(ulong connectionId, int tileX, int tileY, StructureKind structureType, StructureRotation rotation, bool requireBuildTool = false);

    WorldMutationOutcome TryPlaceStructureBatch(ulong connectionId, (int X, int Y)[] tiles, StructureKind structureType, StructureRotation rotation, bool requireBuildTool = false);

    WorldMutationOutcome TryDemolishStructure(ulong connectionId, int tileX, int tileY);

    WorldMutationOutcome TryRepairStructure(ulong connectionId, int tileX, int tileY);

    WorldMutationOutcome TryUninstallStructure(ulong connectionId, int tileX, int tileY);

    WorldMutationOutcome TryToggleDoor(ulong connectionId, int tileX, int tileY);

    WorldMutationOutcome TryToggleNoRoof(ulong connectionId, int tileX, int tileY, bool noRoof);

    OpStatus TryUpdateBuildPermission(ulong connectionId, string targetCharacterName, bool allow);

    OpStatus TrySetResting(ulong connectionId, bool rest);

    OpStatus TrySelectHotbarSlot(ulong connectionId, byte slotIndex);

    OpStatus TryCraftRecipe(ulong connectionId, ushort recipeId, ushort quantity);

    OpStatus TryMoveInventorySlot(ulong connectionId, ushort fromSlot, ushort toSlot, ushort expectedItemId);

    WorldMutationOutcome TryEnhanceInventoryItem(ulong connectionId, ushort slotIndex, ushort protectionItemId, uint deterministicRollSeed = 0U);

    OpStatus TryDropInventoryItem(ulong connectionId, ushort slotIndex, int quantity, ushort expectedItemId);

    OpStatus TrySplitInventorySlot(ulong connectionId, ushort fromSlot, ushort toSlot, ushort quantity, ushort expectedItemId);

    OpStatus TrySortInventory(ulong connectionId);

    OpStatus TryDestroyInventoryItem(ulong connectionId, ushort slotIndex, int quantity, ushort expectedItemId);

    WorldMutationOutcome TryRepairItem(ulong connectionId, ushort slotIndex, ushort expectedItemId, byte steps, RepairVenue venue);

    /// <summary>Runs one Enchanting panel action (ADR-052).</summary>
    WorldMutationOutcome TryEnchantItem(ulong connectionId, ushort slotIndex, ushort expectedItemId, EnchantAction action, ushort scrollItemId, byte lineIndex);

    /// <summary>Runs one socket action at a forge (ADR-093, ADR-099).</summary>
    WorldMutationOutcome TrySocketItem(ulong connectionId, SocketAction action, ushort slotIndex, byte socketIndex, ushort gemSlotIndex);

    OpStatus TryAllocateCharacterPoint(ulong connectionId, PointAllocationKind kind, ushort targetId, ushort amount);

    OpStatus TrySkillTraining(ulong connectionId, ulong npcNetworkId, ushort skillId, Carbon.Contracts.Entities.SkillTrainingOp operation);

    OpStatus TryEquipSkillSlot(ulong connectionId, byte slotIndex, ushort skillId);

    OpStatus TryRespawn(ulong connectionId, Carbon.Contracts.Entities.RespawnMode mode = Carbon.Contracts.Entities.RespawnMode.Sanctuary);

    /// <summary>Spawns, sets, or clears inventory slots for a Creative Mode player (ADR-078).</summary>
    OpStatus TryCreativeSpawnItem(ulong connectionId, ushort itemId, ushort quantity, ushort targetSlot, Carbon.Contracts.Items.CreativeInventoryOp operation);

    /// <summary>Toggles flight / no-clip locomotion for a Creative Mode player (ADR-078).</summary>
    OpStatus TrySetCreativeFlight(ulong connectionId, bool isFlying);

    /// <summary>Consumes one attribute-reset consumable from the backpack and refunds 100% of spent Potential (ADR-081).</summary>
    OpStatus TryCharacterRespec(ulong connectionId);

    /// <summary>Casts the held rod at a water tile (ADR-083).</summary>
    OpStatus TryFishingCast(ulong connectionId, int tileX, int tileY);

    /// <summary>Reels in the running cast (ADR-083).</summary>
    OpStatus TryFishingReel(ulong connectionId);

    /// <summary>Plants, waters, harvests or clears a farm plot (ADR-103).</summary>
    OpStatus TryFarmAction(ulong connectionId, Carbon.Contracts.Maps.FarmActionKind action, int tileX, int tileY);

    OpStatus TryAcceptQuest(ulong connectionId);

    OpStatus TryTurnInQuest(ulong connectionId, ulong npcNetworkId);

    OpStatus TryTrackQuest(ulong connectionId, bool tracked);

    OpStatus TrySkipQuest(ulong connectionId);

    /// <summary>Accepts, gives up or claims a bounty contract of <paramref name="dayNumber"/> (ADR-077).</summary>
    OpStatus TryBountyAction(ulong connectionId, BountyActionKind action, byte slotIndex, int tileX, int tileY, int dayNumber);

    /// <summary>Trades season tokens for an item at the event keeper (ADR-109).</summary>
    OpStatus TrySeasonExchange(ulong connectionId, ulong keeperNetworkId, ushort itemId, ushort quantity);

    OpStatus TrySeasonSwitch(ushort season);

    /// <summary>Digs for the treasure or gives the hunt up (ADR-088).</summary>
    OpStatus TryTreasureAction(ulong connectionId, Carbon.Contracts.Items.TreasureAction action);

    /// <summary>Gets whether the connection's player is dead and waiting to respawn (ADR-031).</summary>
    bool IsPlayerDead(ulong connectionId);

    /// <summary>Gets whether the player's bag is frozen by an open player-to-player trade (ADR-059).</summary>
    bool IsBagFrozen(ulong connectionId);

    /// <summary>Gets whether nothing may leave the character for a place saved apart from it.</summary>
    bool IsBagLocked(ulong connectionId);

    /// <summary>Gets whether the player is in a duel's countdown or fight (ADR-084).</summary>
    bool IsDueling(ulong connectionId);

    OpStatus TryPray(ulong connectionId, int tileX, int tileY);

    OpStatus TryRenameWaystone(ulong connectionId, int tileX, int tileY, string name);

    OpStatus TryPetCommand(ulong connectionId, Carbon.Contracts.Entities.PetAction action, byte slot, byte bagSlot);
}
