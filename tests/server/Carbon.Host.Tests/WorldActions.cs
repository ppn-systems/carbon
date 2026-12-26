// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Contracts.Social;
using System;
using Carbon.Application.World.FastTravel;
using Carbon.Maps.Networking;
using Carbon.Maps.Building.Structures;
using System.Numerics;
using Carbon.Items.Containers;
using System.Collections.Generic;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce;
using Carbon.Application.World;
using Carbon.Application.World.Commands;
using Carbon.Host.Composition;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.S2C;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;

namespace Carbon.Host.Tests;

/// <summary>
/// What tests do to a world without a packet: each call runs on the spot what the tick runs for the queued command, on the
/// class of the feature.
/// </summary>
internal static class WorldActions
{
    public static ValueTask<WorldMutationOutcome> SubmitFishingCastAsync(this AuthoritativeWorld world, ulong connectionId, int tileX, int tileY) =>
        world.Features.FishingRequests.SubmitFishingCastAsync(connectionId, tileX, tileY);

    public static ValueTask<WorldMutationOutcome> SubmitFishingReelAsync(this AuthoritativeWorld world, ulong connectionId) =>
        world.Features.FishingRequests.SubmitFishingReelAsync(connectionId);

    public static OpStatus TryFishingCast(this AuthoritativeWorld world, ulong connectionId, int tileX, int tileY) =>
        RunFishing(world, WorldCommandKind.FishingCast, connectionId, tileX, tileY);

    public static OpStatus TryFishingReel(this AuthoritativeWorld world, ulong connectionId) =>
        RunFishing(world, WorldCommandKind.FishingReel, connectionId, 0, 0);

    private static OpStatus RunFishing(AuthoritativeWorld world, WorldCommandKind kind, ulong connectionId, int tileX, int tileY) =>
        world.Features.FishingRequests.Run(new WorldCommand(kind, connectionId, tileX, tileY, default, default, 0, 0, 0, 0, null!)).Status;


    public static ValueTask<WorldMutationOutcome> SubmitTreasureActionAsync(this AuthoritativeWorld world, ulong connectionId, TreasureAction action) =>
        world.Features.TreasureRequests.SubmitTreasureActionAsync(connectionId, action);

    public static OpStatus TryTreasureAction(this AuthoritativeWorld world, ulong connectionId, TreasureAction action) =>
        world.Features.TreasureRequests.TryTreasureAction(connectionId, action);


    public static ValueTask<WorldMutationOutcome> SubmitQuestAcceptAsync(this AuthoritativeWorld world, ulong connectionId) =>
        world.Features.QuestRequests.SubmitQuestAcceptAsync(connectionId);

    public static ValueTask<WorldMutationOutcome> SubmitQuestTurnInAsync(this AuthoritativeWorld world, ulong connectionId, ulong npcNetworkId) =>
        world.Features.QuestRequests.SubmitQuestTurnInAsync(connectionId, npcNetworkId);

    public static ValueTask<WorldMutationOutcome> SubmitQuestTrackAsync(this AuthoritativeWorld world, ulong connectionId, bool tracked) =>
        world.Features.QuestRequests.SubmitQuestTrackAsync(connectionId, tracked);

    public static ValueTask<WorldMutationOutcome> SubmitQuestSkipAsync(this AuthoritativeWorld world, ulong connectionId) =>
        world.Features.QuestRequests.SubmitQuestSkipAsync(connectionId);

    public static OpStatus TryAcceptQuest(this AuthoritativeWorld world, ulong connectionId) => world.Features.QuestRequests.TryAccept(connectionId);

    public static OpStatus TryTurnInQuest(this AuthoritativeWorld world, ulong connectionId, ulong npcNetworkId) =>
        world.Features.QuestRequests.TryTurnIn(connectionId, npcNetworkId);

    public static OpStatus TryTrackQuest(this AuthoritativeWorld world, ulong connectionId, bool tracked) =>
        world.Features.QuestRequests.TryTrack(connectionId, tracked);

    public static OpStatus TrySkipQuest(this AuthoritativeWorld world, ulong connectionId) => world.Features.QuestRequests.TrySkip(connectionId);


    public static ValueTask<WorldMutationOutcome> SubmitSeasonExchangeAsync(this AuthoritativeWorld world, ulong connectionId, ulong keeperNetworkId, ushort itemId, ushort quantity) =>
        world.Features.SeasonRequests.SubmitSeasonExchangeAsync(connectionId, keeperNetworkId, itemId, quantity);

    public static OpStatus TrySeasonSwitch(this AuthoritativeWorld world, ushort season) => world.Features.Seasons.TrySwitch(season);

    public static OpStatus TrySeasonExchange(this AuthoritativeWorld world, ulong connectionId, ulong keeperNetworkId, ushort itemId, ushort quantity) =>
        world.Features.Seasons.TryExchange(connectionId, keeperNetworkId, itemId, quantity);


    public static ValueTask<WorldMutationOutcome> SubmitPetCommandAsync(this AuthoritativeWorld world, ulong connectionId, PetAction action, byte slot, byte bagSlot) =>
        world.Features.PetStable.SubmitPetCommandAsync(connectionId, action, slot, bagSlot);

    public static OpStatus TryPetCommand(this AuthoritativeWorld world, ulong connectionId, PetAction action, byte slot, byte bagSlot) =>
        world.Features.PetStable.TryCommand(connectionId, action, slot, bagSlot);


    public static ValueTask<WorldMutationOutcome> SubmitFarmActionAsync(this AuthoritativeWorld world, ulong connectionId, FarmActionKind action, int tileX, int tileY) =>
        world.Features.FarmRequests.SubmitFarmActionAsync(connectionId, action, tileX, tileY);

    public static OpStatus TryFarmAction(this AuthoritativeWorld world, ulong connectionId, FarmActionKind action, int tileX, int tileY) =>
        world.Features.FarmRequests.TryFarmAction(connectionId, action, tileX, tileY);

    public static bool TryPopulateFarmPlotSync(this AuthoritativeWorld world, ulong connectionId, int chunkX, int chunkY, int start, FarmPlotSync packet) =>
        world.Features.FarmRequests.TryPopulateFarmPlotSync(connectionId, chunkX, chunkY, start, packet);


    public static ValueTask<WorldMutationOutcome> SubmitShrinePrayAsync(this AuthoritativeWorld world, ulong connectionId, int tileX, int tileY) =>
        world.Features.ShrineRequests.SubmitShrinePrayAsync(connectionId, tileX, tileY);

    public static OpStatus TryPray(this AuthoritativeWorld world, ulong connectionId, int tileX, int tileY) =>
        world.Features.ShrineRequests.TryPray(connectionId, tileX, tileY);


    public static ValueTask<WorldMutationOutcome> SubmitHarvestPropAsync(this AuthoritativeWorld world, ulong connectionId, int tileX, int tileY) =>
        world.Features.Harvest.SubmitHarvestPropAsync(connectionId, tileX, tileY);

    public static WorldMutationOutcome TryHarvestProp(this AuthoritativeWorld world, ulong connectionId, int tileX, int tileY) =>
        world.Features.Harvest.TryHarvestProp(connectionId, tileX, tileY);


    public static ValueTask<LuckyWheelSpinReceipt> SubmitLuckyWheelSpinAsync(this AuthoritativeWorld world, ulong connectionId, ulong npcNetworkId, byte spinCount) =>
        world.Features.LuckyWheel.SubmitLuckyWheelSpinAsync(connectionId, npcNetworkId, spinCount);

    public static bool TryGetInventorySnapshot(this AuthoritativeWorld world, ulong connectionId, List<(ushort SlotIndex, ItemSlot Slot)> output) =>
        world.Features.InventoryRequests.TryGetInventorySnapshot(connectionId, output);

    public static OpStatus EnqueuePickupLoot(this AuthoritativeWorld world, ulong connectionId, ulong lootNetworkId) =>
        world.Features.InventoryRequests.EnqueuePickupLoot(connectionId, lootNetworkId);

    public static ValueTask<WorldMutationOutcome> SubmitSelectHotbarSlotAsync(this AuthoritativeWorld world, ulong connectionId, byte slotIndex) =>
        world.Features.InventoryRequests.SubmitSelectHotbarSlotAsync(connectionId, slotIndex);

    public static ValueTask<WorldMutationOutcome> SubmitCraftRecipeAsync(this AuthoritativeWorld world, ulong connectionId, ushort recipeId, ushort quantity) =>
        world.Features.InventoryRequests.SubmitCraftRecipeAsync(connectionId, recipeId, quantity);

    public static ValueTask<WorldMutationOutcome> SubmitMoveInventorySlotAsync(this AuthoritativeWorld world, ulong connectionId, ushort fromSlot, ushort toSlot, ushort expectedItemId) =>
        world.Features.InventoryRequests.SubmitMoveInventorySlotAsync(connectionId, fromSlot, toSlot, expectedItemId);

    public static ValueTask<WorldMutationOutcome> SubmitSplitInventorySlotAsync(this AuthoritativeWorld world, ulong connectionId, ushort fromSlot, ushort toSlot, ushort quantity, ushort expectedItemId) =>
        world.Features.InventoryRequests.SubmitSplitInventorySlotAsync(connectionId, fromSlot, toSlot, quantity, expectedItemId);

    public static ValueTask<WorldMutationOutcome> SubmitSortInventoryAsync(this AuthoritativeWorld world, ulong connectionId) =>
        world.Features.InventoryRequests.SubmitSortInventoryAsync(connectionId);

    public static ValueTask<WorldMutationOutcome> SubmitDestroyInventoryItemAsync(this AuthoritativeWorld world, ulong connectionId, ushort slotIndex, int quantity, ushort expectedItemId) =>
        world.Features.InventoryRequests.SubmitDestroyInventoryItemAsync(connectionId, slotIndex, quantity, expectedItemId);

    public static ValueTask<WorldMutationOutcome> SubmitDropInventoryItemAsync(this AuthoritativeWorld world, ulong connectionId, ushort slotIndex, int quantity, ushort expectedItemId) =>
        world.Features.InventoryRequests.SubmitDropInventoryItemAsync(connectionId, slotIndex, quantity, expectedItemId);

    public static OpStatus TrySelectHotbarSlot(this AuthoritativeWorld world, ulong connectionId, byte slotIndex) =>
        world.Features.Bag.TrySelectHotbarSlot(connectionId, slotIndex);

    public static OpStatus TryCraftRecipe(this AuthoritativeWorld world, ulong connectionId, ushort recipeId, ushort quantity) =>
        world.Features.Bag.TryCraftRecipe(connectionId, recipeId, quantity);

    public static OpStatus TryMoveInventorySlot(this AuthoritativeWorld world, ulong connectionId, ushort fromSlot, ushort toSlot, ushort expectedItemId = 0) =>
        world.Features.Bag.TryMoveInventorySlot(connectionId, fromSlot, toSlot, expectedItemId);

    public static OpStatus TrySplitInventorySlot(this AuthoritativeWorld world, ulong connectionId, ushort fromSlot, ushort toSlot, ushort quantity, ushort expectedItemId = 0) =>
        world.Features.Bag.TrySplitInventorySlot(connectionId, fromSlot, toSlot, quantity, expectedItemId);

    public static OpStatus TrySortInventory(this AuthoritativeWorld world, ulong connectionId) =>
        world.Features.Bag.TrySortInventory(connectionId);

    public static OpStatus TryDestroyInventoryItem(this AuthoritativeWorld world, ulong connectionId, ushort slotIndex, int quantity, ushort expectedItemId = 0) =>
        world.Features.Bag.TryDestroyInventoryItem(connectionId, slotIndex, quantity, expectedItemId);

    public static OpStatus TryDropInventoryItem(this AuthoritativeWorld world, ulong connectionId, ushort slotIndex, int quantity, ushort expectedItemId = 0) =>
        world.Features.Bag.TryDropInventoryItem(connectionId, slotIndex, quantity, expectedItemId);

    public static ValueTask<WorldMutationOutcome> SubmitUpgradeInventoryItemAsync(this AuthoritativeWorld world, ulong connectionId, ushort slotIndex, ushort protectionItemId = 0) =>
        world.Features.ForgeRequests.SubmitUpgradeInventoryItemAsync(connectionId, slotIndex, protectionItemId);

    public static ValueTask<WorldMutationOutcome> SubmitRepairItemAsync(this AuthoritativeWorld world, ulong connectionId, ushort slotIndex, ushort expectedItemId, byte steps, RepairVenue venue) =>
        world.Features.ForgeRequests.SubmitRepairItemAsync(connectionId, slotIndex, expectedItemId, steps, venue);

    public static ValueTask<WorldMutationOutcome> SubmitEnchantItemAsync(this AuthoritativeWorld world, ulong connectionId, ushort slotIndex, ushort expectedItemId, EnchantAction action, ushort scrollItemId, byte lineIndex) =>
        world.Features.ForgeRequests.SubmitEnchantItemAsync(connectionId, slotIndex, expectedItemId, action, scrollItemId, lineIndex);

    public static ValueTask<WorldMutationOutcome> SubmitSocketItemAsync(this AuthoritativeWorld world, ulong connectionId, SocketAction action, ushort slotIndex, byte socketIndex, ushort gemSlotIndex) =>
        world.Features.ForgeRequests.SubmitSocketItemAsync(connectionId, action, slotIndex, socketIndex, gemSlotIndex);

    public static WorldMutationOutcome TryEnhanceInventoryItem(this AuthoritativeWorld world, ulong connectionId, ushort slotIndex, ushort protectionItemId, uint deterministicRollSeed = 0U) =>
        world.Features.Enhancement.TryEnhanceInventoryItem(connectionId, slotIndex, protectionItemId, deterministicRollSeed);

    public static WorldMutationOutcome TryRepairItem(this AuthoritativeWorld world, ulong connectionId, ushort slotIndex, ushort expectedItemId, byte steps, RepairVenue venue) =>
        world.Features.Wallets.TryRepairItem(connectionId, slotIndex, expectedItemId, steps, venue);

    public static WorldMutationOutcome TryEnchantItem(this AuthoritativeWorld world, ulong connectionId, ushort slotIndex, ushort expectedItemId, EnchantAction action, ushort scrollItemId, byte lineIndex) =>
        world.Features.Enchanting.TryEnchantItem(connectionId, slotIndex, expectedItemId, action, scrollItemId, lineIndex);

    public static WorldMutationOutcome TrySocketItem(this AuthoritativeWorld world, ulong connectionId, SocketAction action, ushort slotIndex, byte socketIndex, ushort gemSlotIndex) =>
        world.Features.Sockets.TrySocketItem(connectionId, action, slotIndex, socketIndex, gemSlotIndex);

    public static ValueTask<WorldMutationOutcome> SubmitCreativeSpawnItemAsync(this AuthoritativeWorld world, ulong connectionId, ushort itemId, ushort quantity, ushort targetSlot, CreativeInventoryOp operation) =>
        world.Features.CreativeRequests.SubmitCreativeSpawnItemAsync(connectionId, itemId, quantity, targetSlot, operation);

    public static ValueTask<WorldMutationOutcome> SubmitCreativeFlightAsync(this AuthoritativeWorld world, ulong connectionId, bool isFlying) =>
        world.Features.CreativeRequests.SubmitCreativeFlightAsync(connectionId, isFlying);

    public static OpStatus TryCreativeSpawnItem(this AuthoritativeWorld world, ulong connectionId, ushort itemId, ushort quantity, ushort targetSlot, CreativeInventoryOp operation) =>
        world.Features.CreativeHand.TryDo(connectionId, itemId, quantity, targetSlot, operation);

    public static OpStatus TrySetCreativeFlight(this AuthoritativeWorld world, ulong connectionId, bool isFlying) =>
        world.Features.CreativeFlight.TrySet(connectionId, isFlying);

    public static bool TryGetInventorySnapshot(this WorldDirectory worlds, ulong connectionId, List<(ushort SlotIndex, ItemSlot Slot)> output) =>
        worlds.ResolveForConnection(connectionId).TryGetInventorySnapshot(connectionId, output);

    public static ValueTask<WorldMutationOutcome> SubmitDestroyInventoryItemAsync(this WorldDirectory worlds, ulong connectionId, ushort slotIndex, int quantity, ushort expectedItemId) =>
        worlds.ResolveForConnection(connectionId).SubmitDestroyInventoryItemAsync(connectionId, slotIndex, quantity, expectedItemId);

    public static ValueTask<RiftStatusSnapshot> SubmitRiftCommandAsync(this WorldDirectory worlds, ulong connectionId, RiftAction action, ulong npcNetworkId, byte tier) =>
        worlds.RiftRequests.SubmitRiftCommandAsync(connectionId, action, npcNetworkId, tier);

    public static ValueTask<TowerStatusSnapshot> SubmitTowerCommandAsync(this WorldDirectory worlds, ulong connectionId, TowerAction action, ulong npcNetworkId, byte floor) =>
        worlds.TowerRequests.SubmitTowerCommandAsync(connectionId, action, npcNetworkId, floor);

    public static void EnqueueMoveInput(this AuthoritativeWorld world, ulong connectionId, uint clientTick, Vector2 direction, bool sprint, bool jump = false) =>
        world.Features.InputRequests.EnqueueMoveInput(connectionId, clientTick, direction, sprint, jump);

    public static OpStatus EnqueueAttackInput(this AuthoritativeWorld world, ulong connectionId, ulong targetNetworkId, Vector2 aimWorldPosition, byte abilitySlot) =>
        world.Features.InputRequests.EnqueueAttackInput(connectionId, targetNetworkId, aimWorldPosition, abilitySlot);

    public static ValueTask<WorldMutationOutcome> SubmitAllocateCharacterPointAsync(this AuthoritativeWorld world, ulong connectionId, PointAllocationKind kind, ushort targetId, ushort amount = 1) =>
        world.Features.ProgressionRequests.SubmitAllocateCharacterPointAsync(connectionId, kind, targetId, amount);

    public static ValueTask<WorldMutationOutcome> SubmitSkillTrainingAsync(this AuthoritativeWorld world, ulong connectionId, ulong npcNetworkId, ushort skillId, SkillTrainingOp operation) =>
        world.Features.ProgressionRequests.SubmitSkillTrainingAsync(connectionId, npcNetworkId, skillId, operation);

    public static ValueTask<WorldMutationOutcome> SubmitEquipSkillAsync(this AuthoritativeWorld world, ulong connectionId, byte slotIndex, ushort skillId) =>
        world.Features.ProgressionRequests.SubmitEquipSkillAsync(connectionId, slotIndex, skillId);

    public static ValueTask<WorldMutationOutcome> SubmitCharacterRespecAsync(this AuthoritativeWorld world, ulong connectionId) =>
        world.Features.ProgressionRequests.SubmitCharacterRespecAsync(connectionId);

    public static ValueTask<WorldMutationOutcome> SubmitSetRestingAsync(this AuthoritativeWorld world, ulong connectionId, bool rest) =>
        world.Features.SurvivalRequests.SubmitSetRestingAsync(connectionId, rest);

    public static ValueTask<WorldMutationOutcome> SubmitRespawnAsync(this AuthoritativeWorld world, ulong connectionId, RespawnMode mode = RespawnMode.Sanctuary) =>
        world.Features.SurvivalRequests.SubmitRespawnAsync(connectionId, mode);

    public static OpStatus TryAllocateCharacterPoint(this AuthoritativeWorld world, ulong connectionId, PointAllocationKind kind, ushort targetId, ushort amount = 1) =>
        world.Features.ProgressionRequests.TryAllocateCharacterPoint(connectionId, kind, targetId, amount);

    public static OpStatus TrySkillTraining(this AuthoritativeWorld world, ulong connectionId, ulong npcNetworkId, ushort skillId, SkillTrainingOp operation) =>
        world.Features.ProgressionRequests.TrySkillTraining(connectionId, npcNetworkId, skillId, operation);

    public static OpStatus TryEquipSkillSlot(this AuthoritativeWorld world, ulong connectionId, byte slotIndex, ushort skillId) =>
        world.Features.ProgressionRequests.TryEquipSkillSlot(connectionId, slotIndex, skillId);

    public static OpStatus TryCharacterRespec(this AuthoritativeWorld world, ulong connectionId) =>
        world.Features.ProgressionRequests.TryCharacterRespec(connectionId);

    public static OpStatus TrySetResting(this AuthoritativeWorld world, ulong connectionId, bool rest) =>
        world.Features.Survival.TrySetResting(connectionId, rest);

    public static OpStatus TryRespawn(this AuthoritativeWorld world, ulong connectionId, RespawnMode mode = RespawnMode.Sanctuary) =>
        world.Features.Death.TryRespawn(connectionId, mode);

    public static OpStatus EnqueueAttackInput(this WorldDirectory worlds, ulong connectionId, ulong targetNetworkId, Vector2 aimWorldPosition, byte abilitySlot) =>
        worlds.ResolveForConnection(connectionId).EnqueueAttackInput(connectionId, targetNetworkId, aimWorldPosition, abilitySlot);

    public static ValueTask<WorldMutationOutcome> SubmitRespawnAsync(this WorldDirectory worlds, ulong connectionId, RespawnMode mode = RespawnMode.Sanctuary) =>
        worlds.SurvivalRequests.SubmitRespawnAsync(connectionId, mode);

    public static ValueTask<WorldMutationOutcome> SubmitPlaceStructureAsync(this AuthoritativeWorld world, ulong connectionId, int tileX, int tileY, StructureKind structureType, StructureRotation rotation = StructureRotation.North) =>
        world.Features.BuildingRequests.SubmitPlaceStructureAsync(connectionId, tileX, tileY, structureType, rotation);

    public static ValueTask<WorldMutationOutcome> SubmitPlaceStructureBatchAsync(this AuthoritativeWorld world, ulong connectionId, (int X, int Y)[] tiles, StructureKind structureType, StructureRotation rotation = StructureRotation.North) =>
        world.Features.BuildingRequests.SubmitPlaceStructureBatchAsync(connectionId, tiles, structureType, rotation);

    public static ValueTask<WorldMutationOutcome> SubmitDemolishStructureAsync(this AuthoritativeWorld world, ulong connectionId, int tileX, int tileY) =>
        world.Features.BuildingRequests.SubmitDemolishStructureAsync(connectionId, tileX, tileY);

    public static ValueTask<WorldMutationOutcome> SubmitRepairStructureAsync(this AuthoritativeWorld world, ulong connectionId, int tileX, int tileY) =>
        world.Features.BuildingRequests.SubmitRepairStructureAsync(connectionId, tileX, tileY);

    public static ValueTask<WorldMutationOutcome> SubmitUninstallStructureAsync(this AuthoritativeWorld world, ulong connectionId, int tileX, int tileY) =>
        world.Features.BuildingRequests.SubmitUninstallStructureAsync(connectionId, tileX, tileY);

    public static ValueTask<WorldMutationOutcome> SubmitToggleDoorAsync(this AuthoritativeWorld world, ulong connectionId, int tileX, int tileY) =>
        world.Features.BuildingRequests.SubmitToggleDoorAsync(connectionId, tileX, tileY);

    public static ValueTask<WorldMutationOutcome> SubmitToggleNoRoofAsync(this AuthoritativeWorld world, ulong connectionId, int tileX, int tileY, bool noRoof) =>
        world.Features.BuildingRequests.SubmitToggleNoRoofAsync(connectionId, tileX, tileY, noRoof);

    public static ValueTask<WorldMutationOutcome> SubmitBuildPermissionUpdateAsync(this AuthoritativeWorld world, ulong connectionId, string targetCharacterName, bool allow) =>
        world.Features.BuildRightsRequests.SubmitBuildPermissionUpdateAsync(connectionId, targetCharacterName, allow);

    public static bool TryPopulateChunkDeltaPacket(this AuthoritativeWorld world, ulong connectionId, int chunkX, int chunkY, uint knownRevision, MapChunkDelta target, bool isEndOfStream = true, ChunkDeltaColumns? columns = null) =>
        world.Features.ChunkDeltas.TryPopulateChunkDeltaPacket(connectionId, chunkX, chunkY, knownRevision, target, isEndOfStream, columns);

    public static WorldMutationOutcome TryPlaceStructure(this AuthoritativeWorld world, ulong connectionId, int tileX, int tileY, StructureKind structureType, StructureRotation rotation = StructureRotation.North, bool requireBuildTool = false) =>
        world.Features.Building.TryPlaceStructure(connectionId, tileX, tileY, structureType, rotation, requireBuildTool);

    public static WorldMutationOutcome TryPlaceStructureBatch(this AuthoritativeWorld world, ulong connectionId, (int X, int Y)[] tiles, StructureKind structureType, StructureRotation rotation = StructureRotation.North, bool requireBuildTool = false) =>
        world.Features.Building.TryPlaceStructureBatch(connectionId, tiles, structureType, rotation, requireBuildTool);

    public static WorldMutationOutcome TryDemolishStructure(this AuthoritativeWorld world, ulong connectionId, int tileX, int tileY) =>
        world.Features.Building.TryDemolishStructure(connectionId, tileX, tileY);

    public static WorldMutationOutcome TryRepairStructure(this AuthoritativeWorld world, ulong connectionId, int tileX, int tileY) =>
        world.Features.Building.TryRepairStructure(connectionId, tileX, tileY);

    public static WorldMutationOutcome TryUninstallStructure(this AuthoritativeWorld world, ulong connectionId, int tileX, int tileY) =>
        world.Features.Building.TryUninstallStructure(connectionId, tileX, tileY);

    public static WorldMutationOutcome TryToggleDoor(this AuthoritativeWorld world, ulong connectionId, int tileX, int tileY) =>
        world.Features.Building.TryToggleDoor(connectionId, tileX, tileY);

    public static WorldMutationOutcome TryToggleNoRoof(this AuthoritativeWorld world, ulong connectionId, int tileX, int tileY, bool noRoof) =>
        world.Features.Building.TryToggleNoRoof(connectionId, tileX, tileY, noRoof);

    public static OpStatus TryUpdateBuildPermission(this AuthoritativeWorld world, ulong connectionId, string targetCharacterName, bool allow) =>
        world.Features.BuildRightsRequests.TryUpdate(connectionId, targetCharacterName, allow);

    public static OpStatus TryRenameWaystone(this AuthoritativeWorld world, ulong connectionId, int tileX, int tileY, string name) =>
        world.Features.WaystoneRequests.TryRename(connectionId, tileX, tileY, name);

    public static OpStatus TryBountyAction(this AuthoritativeWorld world, ulong connectionId, BountyActionKind action, byte slotIndex, int tileX, int tileY, int dayNumber) =>
        world.Features.WorldBounties.TryActLocked(connectionId, action, slotIndex, tileX, tileY, dayNumber);

    public static async ValueTask<WaystoneListOutcome> SubmitWaystoneCommandAsync(
        this AuthoritativeWorld world, ulong connectionId, WaystoneCommandKind kind, int tileX, int tileY, string name)
    {
        if (kind == WaystoneCommandKind.Rename)
        {
            WorldMutationOutcome renamed = await world.Features.WaystoneRequests.SubmitRenameAsync(connectionId, tileX, tileY, name).ConfigureAwait(false);
            if (renamed.Status != OpStatus.Ok)
            {
                return WaystoneListOutcome.Failed(renamed.Status);
            }
        }

        return WaystoneLists.Build(world, [world], world, connectionId, tileX, tileY);
    }

    public static ValueTask<WorldMutationOutcome> SubmitBuildPermissionUpdateAsync(this WorldDirectory worlds, ulong connectionId, string targetCharacterName, bool allow) =>
        worlds.BuildRights.SubmitBuildPermissionUpdateAsync(connectionId, targetCharacterName, allow);

    public static ValueTask<WorldTransferOutcome> SubmitPortalInteractAsync(this WorldDirectory worlds, ulong connectionId, string targetWorldId, int portalTileX, int portalTileY) =>
        worlds.Travel.SubmitPortalInteractAsync(connectionId, targetWorldId, portalTileX, portalTileY);

    public static ValueTask<WaystoneListOutcome> SubmitWaystoneCommandAsync(
        this WorldDirectory worlds, ulong connectionId, WaystoneCommandKind kind, int tileX, int tileY, string name) =>
        worlds.Travel.SubmitWaystoneCommandAsync(connectionId, kind, tileX, tileY, name);

    public static ValueTask<WorldMutationOutcome> SubmitGuildWarCommandAsync(this WorldDirectory worlds, ulong connectionId, GuildWarAction action, string targetTag) =>
        worlds.GuildWarDesk.SubmitGuildWarCommandAsync(connectionId, action, targetTag);

    public static OpStatus TryShareWithCharacter(this AuthoritativeWorld world, ulong connectionId, Guid guestCharacterId, bool allow) =>
        world.Features.BuildRightsRequests.TryShare(connectionId, guestCharacterId, allow);

    extension(AuthoritativeWorld world)
    {
        public IWorldTradeService Trade => world.Features.Trade;

        public IWorldDuelService Duels => world.Features.Duels;

        public IWorldBountyService Bounties => world.Features.WorldBounties;

        public IWorldPlayerTradeService PlayerTrade => world.Features.PlayerTrade;

        public IWorldStorageService Storage => world.Features.Chests;

        public IWorldSmeltingService Smelting => world.Features.Furnaces;
    }

    extension(WorldDirectory worlds)
    {
        public IWorldDuelService DuelsOf(ulong connectionId) => new WorldPorts(worlds).Duels.Resolve(connectionId);

        public IWorldPlayerTradeService PlayerTradeOf(ulong connectionId) => new WorldPorts(worlds).PlayerTrade.Resolve(connectionId);

        public IWorldStorageService StorageOf(ulong connectionId) => new WorldPorts(worlds).Storage.Resolve(connectionId);
    }
}
