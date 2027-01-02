// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Activities;
using Carbon.Abstractions.World.Commerce;
using Carbon.Abstractions.World.Travel;
using Carbon.Application.World;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Creative;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Activities;
using Carbon.Combat.War;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Death;
using Carbon.Contracts.Entities.Growth;
using Carbon.Contracts.Items.Forge;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Chunks.S2C;
using Carbon.Contracts.Maps.Farming.S2C;
using Carbon.Creatures.Pets;
using Carbon.Economy.Enchanting;
using Carbon.Economy.Enhancement;
using Carbon.Economy.Gems;
using Carbon.Economy.Gems.Drilling;
using Carbon.Items.Containers;
using Carbon.Maps.Farming;
using Carbon.Maps.Networking;
using Carbon.Progression.Characters;
using Carbon.Runtime.Composition;
using Carbon.Simulation.Fishing;
using FluentAssertions;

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

    public static OpStatus TryPlayFishFight(this AuthoritativeWorld world, ulong connectionId, int firstStep, int count, ulong held) =>
        world.Features.FishingRequests.Run(new WorldCommand(
            WorldCommandKind.FishingPlay, connectionId, unchecked((int)(uint)held), unchecked((int)(held >> 32)),
            default, default, (ushort)firstStep, (ushort)count, 0, 0)).Status;

    /// <summary>
    /// Sends the next half second of a player who holds the mark in the middle of the zone and reacts at once, and says
    /// whether the contest still runs. The world has to step <see cref="FightBatchTicks"/> before the next one.
    /// </summary>
    public static bool PlayFishBatch(this AuthoritativeWorld world, ulong connectionId)
    {
        world.Players.TryGetByConnection(connectionId, out PlayerState? angler).Should().BeTrue();
        // Rubbish is landed at the strike, with no contest to play (ADR-209 D7).
        FishFight? fight = angler!.Fishing.Fight;
        if (fight is null)
        {
            return false;
        }

        FishFightState state = fight.State;
        int first = state.Step;
        (int count, ulong held) = HoldingTheMark(fight.Setup, ref state, FightBatchTicks);
        world.TryPlayFishFight(connectionId, first, count, held).Should().Be(OpStatus.Ok);
        return angler.Fishing.Phase == FishingPhase.Fighting;
    }

    /// <summary>Plays the running contest to its end, stepping a world of 30 ticks a second.</summary>
    public static void LandFish(this AuthoritativeWorld world, ulong connectionId)
    {
        while (world.PlayFishBatch(connectionId))
        {
            for (int tick = 0; tick < FightBatchTicks; tick++)
            {
                world.StepFixedTick();
            }
        }
    }

    /// <summary>The next steps of that player from <paramref name="state"/>, at most <paramref name="most"/>, as bits.</summary>
    public static (int Count, ulong Held) HoldingTheMark(FishFightSetup setup, ref FishFightState state, int most)
    {
        ulong held = 0UL;
        int count = 0;
        for (; count < most && state.Outcome == FishFightOutcome.Running; count++)
        {
            bool holds = state.Mark > state.Zone + (setup.ZoneSize / 2) + (state.Speed * 4);
            held |= holds ? 1UL << count : 0UL;
            FishFightRule.Step(setup, ref state, holds);
        }

        return (count, held);
    }

    public const int FightBatchTicks = 15;

    private static OpStatus RunFishing(AuthoritativeWorld world, WorldCommandKind kind, ulong connectionId, int tileX, int tileY) =>
        world.Features.FishingRequests.Run(new WorldCommand(kind, connectionId, tileX, tileY, default, default, 0, 0, 0, 0)).Status;



    public static ValueTask<WorldMutationOutcome> SubmitQuestAcceptAsync(this AuthoritativeWorld world, ulong connectionId) =>
        world.Features.QuestRequests.SubmitQuestAcceptAsync(connectionId);

    public static ValueTask<WorldMutationOutcome> SubmitQuestTurnInAsync(
        this AuthoritativeWorld world, ulong connectionId, ulong npcNetworkId, byte answer = 0) =>
        world.Features.QuestRequests.SubmitQuestTurnInAsync(connectionId, npcNetworkId, answer);

    public static ValueTask<WorldMutationOutcome> SubmitQuestTrackAsync(this AuthoritativeWorld world, ulong connectionId, bool tracked) =>
        world.Features.QuestRequests.SubmitQuestTrackAsync(connectionId, tracked);

    public static ValueTask<WorldMutationOutcome> SubmitQuestSkipAsync(this AuthoritativeWorld world, ulong connectionId) =>
        world.Features.QuestRequests.SubmitQuestSkipAsync(connectionId);

    public static OpStatus TryAcceptQuest(this AuthoritativeWorld world, ulong connectionId) => world.Features.QuestChoices.TryAccept(connectionId);

    public static OpStatus TryTurnInQuest(this AuthoritativeWorld world, ulong connectionId, ulong npcNetworkId, byte answer = 0) =>
        world.Features.QuestChoices.TryTurnIn(connectionId, npcNetworkId, answer);

    public static OpStatus TryTrackQuest(this AuthoritativeWorld world, ulong connectionId, bool tracked) =>
        world.Features.QuestChoices.TryTrack(connectionId, tracked);

    public static OpStatus TrySkipQuest(this AuthoritativeWorld world, ulong connectionId) => world.Features.QuestChoices.TrySkip(connectionId);


    public static ValueTask<WorldMutationOutcome> SubmitSeasonExchangeAsync(this AuthoritativeWorld world, ulong connectionId, ulong keeperNetworkId, ushort itemId, ushort quantity) =>
        world.Features.SeasonRequests.SubmitSeasonExchangeAsync(connectionId, keeperNetworkId, itemId, quantity);

    public static OpStatus TrySeasonSwitch(this AuthoritativeWorld world, ushort season) => world.Features.SeasonNow.TrySwitch(season);

    public static OpStatus TrySeasonExchange(this AuthoritativeWorld world, ulong connectionId, ulong keeperNetworkId, ushort itemId, ushort quantity)
    {
        lock (world.Gate)
        {
            return world.Features.FestivalExchange.TryExchangeLocked(connectionId, keeperNetworkId, itemId, quantity);
        }
    }


    public static ValueTask<WorldMutationOutcome> SubmitPetCommandAsync(this AuthoritativeWorld world, ulong connectionId, PetAction action, byte slot, byte bagSlot) =>
        world.Features.PetStable.SubmitPetCommandAsync(connectionId, action, slot, bagSlot);

    public static OpStatus TryPetCommand(this AuthoritativeWorld world, ulong connectionId, PetAction action, byte slot, byte bagSlot) =>
        world.Features.PetStable.TryCommand(connectionId, action, slot, bagSlot);


    public static ValueTask<WorldMutationOutcome> SubmitFarmActionAsync(this AuthoritativeWorld world, ulong connectionId, FarmActionKind action, int tileX, int tileY) =>
        action switch
        {
            FarmActionKind.Plant => world.Features.FarmRequests.SubmitPlantAsync(connectionId, tileX, tileY),
            FarmActionKind.Water => world.Features.FarmRequests.SubmitWaterAsync(connectionId, tileX, tileY),
            FarmActionKind.Harvest => world.Features.FarmRequests.SubmitHarvestAsync(connectionId, tileX, tileY),
            FarmActionKind.Clear => world.Features.FarmRequests.SubmitClearPlotAsync(connectionId, tileX, tileY),
            FarmActionKind.None or _ => throw new ArgumentOutOfRangeException(nameof(action)),
        };

    public static OpStatus TryFarmAction(this AuthoritativeWorld world, ulong connectionId, FarmActionKind action, int tileX, int tileY) =>
        world.Features.FarmRequests.TryFarmAction(connectionId, action, tileX, tileY);

    public static bool TryPopulateFarmPlotSync(this AuthoritativeWorld world, ulong connectionId, int chunkX, int chunkY, int start, FarmPlotsChangedEvent packet) =>
        world.Features.FarmRequests.TryPopulateFarmPlotSync(connectionId, chunkX, chunkY, start, packet);


    public static OpStatus TryPray(this AuthoritativeWorld world, ulong connectionId, int tileX, int tileY) =>
        world.Features.ShrineRequests.TryPray(connectionId, tileX, tileY);


    public static ValueTask<WorldMutationOutcome> SubmitHarvestPropAsync(this AuthoritativeWorld world, ulong connectionId, int tileX, int tileY) =>
        world.Features.Harvest.SubmitHarvestPropAsync(connectionId, tileX, tileY);

    public static WorldMutationOutcome TryHarvestProp(this AuthoritativeWorld world, ulong connectionId, int tileX, int tileY) =>
        world.Features.Harvest.Run(new WorldCommand(
            WorldCommandKind.HarvestProp, connectionId, tileX, tileY, default, default, 0, 0, 0, 0));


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
        world.Features.HotbarSelection.Run(Command(WorldCommandKind.SelectHotbarSlot, connectionId, slotIndex)).Status;

    public static OpStatus TryCraftRecipe(this AuthoritativeWorld world, ulong connectionId, ushort recipeId, ushort quantity) =>
        world.Features.CraftWork.Run(Command(WorldCommandKind.CraftRecipe, connectionId, recipeId, quantity)).Status;

    public static OpStatus TryMoveInventorySlot(this AuthoritativeWorld world, ulong connectionId, ushort fromSlot, ushort toSlot, ushort expectedItemId = 0) =>
        world.Features.SlotArrangement.Run(Command(WorldCommandKind.MoveInventorySlot, connectionId, fromSlot, toSlot, arg3: expectedItemId)).Status;

    public static OpStatus TrySplitInventorySlot(this AuthoritativeWorld world, ulong connectionId, ushort fromSlot, ushort toSlot, ushort quantity, ushort expectedItemId = 0) =>
        world.Features.SlotArrangement.Run(Command(WorldCommandKind.SplitInventorySlot, connectionId, fromSlot, toSlot, quantity, expectedItemId)).Status;

    public static OpStatus TrySortInventory(this AuthoritativeWorld world, ulong connectionId) =>
        world.Features.SlotArrangement.Run(Command(WorldCommandKind.SortInventory, connectionId)).Status;

    public static OpStatus TryDestroyInventoryItem(this AuthoritativeWorld world, ulong connectionId, ushort slotIndex, int quantity, ushort expectedItemId = 0) =>
        world.Features.SlotArrangement.Run(Command(WorldCommandKind.DestroyInventoryItem, connectionId, slotIndex, arg2: quantity, arg3: expectedItemId)).Status;

    public static OpStatus TryDropInventoryItem(this AuthoritativeWorld world, ulong connectionId, ushort slotIndex, int quantity, ushort expectedItemId = 0) =>
        world.Features.ItemDrop.Run(Command(WorldCommandKind.DropInventoryItem, connectionId, slotIndex, arg2: quantity, arg3: expectedItemId)).Status;

    public static async ValueTask<WorldMutationOutcome> SubmitUpgradeInventoryItemAsync(this AuthoritativeWorld world, ulong connectionId, ushort slotIndex, ushort protectionItemId = 0) =>
        new((await world.Features.ForgeRequests.SubmitUpgradeInventoryItemAsync(connectionId, slotIndex, protectionItemId, 1).ConfigureAwait(false)).Status, 0U);

    public static ValueTask<WorldMutationOutcome> SubmitRepairItemAsync(this AuthoritativeWorld world, ulong connectionId, ushort slotIndex, ushort expectedItemId, byte steps, RepairVenue venue) =>
        world.Features.ForgeRequests.SubmitRepairItemAsync(connectionId, slotIndex, expectedItemId, steps, venue);

    public static ValueTask<WorldMutationOutcome> SubmitEnchantItemAsync(this AuthoritativeWorld world, ulong connectionId, ushort slotIndex, ushort expectedItemId, EnchantAction action, ushort scrollItemId, byte lineIndex) =>
        action switch
        {
            EnchantAction.Enchant => world.Features.ForgeRequests.SubmitEnchantAsync(connectionId, slotIndex, expectedItemId, scrollItemId),
            EnchantAction.Cleanse => world.Features.ForgeRequests.SubmitCleanseAsync(connectionId, slotIndex, expectedItemId, scrollItemId, lineIndex),
            EnchantAction.Reroll => world.Features.ForgeRequests.SubmitRerollAsync(connectionId, slotIndex, expectedItemId, scrollItemId, lineIndex),
            _ => throw new ArgumentOutOfRangeException(nameof(action)),
        };

    public static ValueTask<WorldMutationOutcome> SubmitSocketItemAsync(this AuthoritativeWorld world, ulong connectionId, SocketAction action, ushort slotIndex, byte socketIndex, ushort gemSlotIndex) =>
        action switch
        {
            SocketAction.Insert => world.Features.ForgeRequests.SubmitSetGemAsync(connectionId, slotIndex, socketIndex, gemSlotIndex),
            SocketAction.Remove => world.Features.ForgeRequests.SubmitRemoveGemAsync(connectionId, slotIndex, socketIndex),
            SocketAction.Cut => world.Features.ForgeRequests.SubmitCutGemAsync(connectionId, slotIndex),
            SocketAction.Combine => world.Features.ForgeRequests.SubmitCombineGemsAsync(connectionId, slotIndex),
            SocketAction.CombineAll => world.Features.ForgeRequests.SubmitCombineAllGemsAsync(connectionId, (GemKind)socketIndex),
            _ => throw new ArgumentOutOfRangeException(nameof(action)),
        };

    public static WorldMutationOutcome TryEnhanceInventoryItem(this AuthoritativeWorld world, ulong connectionId, ushort slotIndex, ushort protectionItemId) =>
        world.TryEnhanceSeries(connectionId, slotIndex, protectionItemId, 1, new ForgeSeriesReport());

    /// <summary>A series of at most <paramref name="attempts"/> attempts (ADR-197); <paramref name="report"/> takes what it did.</summary>
    public static WorldMutationOutcome TryEnhanceSeries(this AuthoritativeWorld world, ulong connectionId, ushort slotIndex, ushort protectionItemId, byte attempts, ForgeSeriesReport report) =>
        world.Features.EnhanceWork.Run(
            Command(WorldCommandKind.UpgradeInventoryItem, connectionId, slotIndex, protectionItemId, attempts) with { Payload = report });

    /// <summary>A series of at most <paramref name="attempts"/> attempts at drilling (ADR-197); <paramref name="report"/> takes what it did.</summary>
    public static WorldMutationOutcome TryDrillSeries(this AuthoritativeWorld world, ulong connectionId, ushort slotIndex, byte attempts, DrillSeriesReport report) =>
        world.Features.DrillWork.Run(Command(WorldCommandKind.DrillSocket, connectionId, slotIndex, attempts) with { Payload = report });

    public static WorldMutationOutcome TryRepairItem(this AuthoritativeWorld world, ulong connectionId, ushort slotIndex, ushort expectedItemId, byte steps, RepairVenue venue) =>
        world.Features.RepairWork.Run(Command(WorldCommandKind.RepairItem, connectionId, slotIndex, expectedItemId, steps, (ushort)venue));

    public static WorldMutationOutcome TryEnchantItem(this AuthoritativeWorld world, ulong connectionId, ushort slotIndex, ushort expectedItemId, EnchantAction action, ushort scrollItemId, byte lineIndex) =>
        world.Features.EnchantWork.Run(Command(
            WorldCommandKind.EnchantItem, connectionId, slotIndex, expectedItemId, (byte)action | (lineIndex << 8), scrollItemId));

    public static WorldMutationOutcome TrySocketItem(this AuthoritativeWorld world, ulong connectionId, SocketAction action, ushort slotIndex, byte socketIndex, ushort gemSlotIndex) =>
        world.Features.SocketWork.Run(Command(WorldCommandKind.SocketItem, connectionId, slotIndex, gemSlotIndex, (byte)action | (socketIndex << 8)));

    // One command as the queue builds it, run at once by its handler: no gate of the queue stands before it.
    private static WorldCommand Command(
        WorldCommandKind kind, ulong connectionId, ushort arg0 = 0, ushort arg1 = 0, int arg2 = 0, ushort arg3 = 0) =>
        new(kind, connectionId, 0, 0, default, default, arg0, arg1, arg2, arg3);

    public static ValueTask<WorldMutationOutcome> SubmitCreativeSpawnItemAsync(this AuthoritativeWorld world, ulong connectionId, ushort itemId, ushort quantity, ushort targetSlot, CreativeInventoryOp operation) =>
        operation switch
        {
            CreativeInventoryOp.SetSlot => world.Features.CreativeRequests.SubmitCreativeSetSlotAsync(connectionId, itemId, quantity, targetSlot),
            CreativeInventoryOp.ClearBackpack => world.Features.CreativeRequests.SubmitCreativeClearAsync(connectionId),
            CreativeInventoryOp.AddToBag or _ => world.Features.CreativeRequests.SubmitCreativeAddAsync(connectionId, itemId, quantity),
        };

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

    public static void EnqueueMoveInput(this AuthoritativeWorld world, ulong connectionId, uint clientTick, Vector2 direction, bool sprint, bool jump = false) =>
        world.Features.InputRequests.EnqueueMoveInput(connectionId, clientTick, direction, sprint, jump);

    public static OpStatus EnqueueAttackInput(this AuthoritativeWorld world, ulong connectionId, ulong targetNetworkId, Vector2 aimWorldPosition, byte abilitySlot) =>
        world.Features.InputRequests.EnqueueAttackInput(connectionId, targetNetworkId, aimWorldPosition, abilitySlot);

    public static ValueTask<WorldMutationOutcome> SubmitAllocateCharacterPointAsync(this AuthoritativeWorld world, ulong connectionId, PointAllocationKind kind, ushort targetId, ushort amount = 1) =>
        world.Features.ProgressionRequests.SubmitAllocateCharacterPointAsync(connectionId, kind, targetId, amount);

    public static ValueTask<WorldMutationOutcome> SubmitCharacterRespecAsync(this AuthoritativeWorld world, ulong connectionId) =>
        world.Features.ProgressionRequests.SubmitCharacterRespecAsync(connectionId);

    public static ValueTask<WorldMutationOutcome> SubmitSetRestingAsync(this AuthoritativeWorld world, ulong connectionId, bool rest) =>
        world.Features.SurvivalRequests.SubmitSetRestingAsync(connectionId, rest);

    public static ValueTask<WorldMutationOutcome> SubmitRespawnAsync(this AuthoritativeWorld world, ulong connectionId, RespawnMode mode = RespawnMode.Sanctuary) =>
        world.Features.SurvivalRequests.SubmitRespawnAsync(connectionId, mode);

    public static OpStatus TryAllocateCharacterPoint(this AuthoritativeWorld world, ulong connectionId, PointAllocationKind kind, ushort targetId, ushort amount = 1) =>
        RunProgression(world, new WorldCommand(WorldCommandKind.AllocateCharacterPoint, connectionId, 0, 0, default, default, (ushort)kind, targetId, amount, 0));

    public static OpStatus TrySkillTraining(this AuthoritativeWorld world, ulong connectionId, ulong npcNetworkId, ushort skillId, SkillTrainingOp operation) =>
        RunProgression(world, new WorldCommand(
            WorldCommandKind.SkillTraining, connectionId, unchecked((int)(uint)npcNetworkId), unchecked((int)(uint)(npcNetworkId >> 32)),
            default, default, skillId, (ushort)operation, 0, 0));

    public static OpStatus TryEquipSkillSlot(this AuthoritativeWorld world, ulong connectionId, byte slotIndex, ushort skillId) =>
        RunProgression(world, new WorldCommand(WorldCommandKind.EquipSkillSlot, connectionId, 0, 0, default, default, slotIndex, skillId, 0, 0));

    public static OpStatus TryCharacterRespec(this AuthoritativeWorld world, ulong connectionId) =>
        RunProgression(world, new WorldCommand(WorldCommandKind.CharacterRespec, connectionId, 0, 0, default, default, 0, 0, 0, 0));

    private static OpStatus RunProgression(AuthoritativeWorld world, in WorldCommand command) =>
        world.Features.ProgressionRequests.Run(in command).Status;

    public static OpStatus TrySetResting(this AuthoritativeWorld world, ulong connectionId, bool rest) =>
        world.Features.SurvivalRequests.TrySetResting(connectionId, rest);

    public static OpStatus TryRespawn(this AuthoritativeWorld world, ulong connectionId, RespawnMode mode = RespawnMode.Sanctuary) =>
        world.Features.SurvivalRequests.TryRespawn(connectionId, mode);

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

    public static bool TryPopulateChunkDeltaPacket(this AuthoritativeWorld world, ulong connectionId, int chunkX, int chunkY, uint knownRevision, FetchMapChunkReply target, bool isEndOfStream = true, ChunkDeltaColumns? columns = null) =>
        world.Features.ChunkDeltas.TryPopulateChunkDeltaPacket(connectionId, chunkX, chunkY, knownRevision, target, isEndOfStream, columns);

    public static WorldMutationOutcome TryPlaceStructure(this AuthoritativeWorld world, ulong connectionId, int tileX, int tileY, StructureKind structureType, StructureRotation rotation = StructureRotation.North, bool requireBuildTool = false) =>
        world.Features.Placements.TryPlace(connectionId, tileX, tileY, structureType, rotation, requireBuildTool);

    public static WorldMutationOutcome TryPlaceStructureBatch(this AuthoritativeWorld world, ulong connectionId, (int X, int Y)[] tiles, StructureKind structureType, StructureRotation rotation = StructureRotation.North, bool requireBuildTool = false) =>
        world.Features.Placements.TryPlaceBatch(connectionId, tiles, structureType, rotation, requireBuildTool);

    public static WorldMutationOutcome TryDemolishStructure(this AuthoritativeWorld world, ulong connectionId, int tileX, int tileY) =>
        world.Features.Structures.TryDemolish(connectionId, tileX, tileY);

    public static WorldMutationOutcome TryRepairStructure(this AuthoritativeWorld world, ulong connectionId, int tileX, int tileY) =>
        world.Features.Structures.TryRepair(connectionId, tileX, tileY);

    public static WorldMutationOutcome TryUninstallStructure(this AuthoritativeWorld world, ulong connectionId, int tileX, int tileY) =>
        world.Features.Structures.TryUninstall(connectionId, tileX, tileY);

    public static WorldMutationOutcome TryToggleDoor(this AuthoritativeWorld world, ulong connectionId, int tileX, int tileY) =>
        world.Features.DoorRequests.TryToggle(connectionId, tileX, tileY);

    public static WorldMutationOutcome TryToggleNoRoof(this AuthoritativeWorld world, ulong connectionId, int tileX, int tileY, bool noRoof) =>
        world.Features.Structures.TryToggleNoRoof(connectionId, tileX, tileY, noRoof);

    public static OpStatus TryUpdateBuildPermission(this AuthoritativeWorld world, ulong connectionId, string targetCharacterName, bool allow) =>
        world.Features.BuildRightsRequests.TryUpdate(connectionId, targetCharacterName, allow);

    public static ValueTask<WorldMutationOutcome> SubmitBuildPermissionUpdateAsync(this WorldDirectory worlds, ulong connectionId, string targetCharacterName, bool allow) =>
        worlds.BuildRights.SubmitBuildPermissionUpdateAsync(connectionId, targetCharacterName, allow);

    public static ValueTask<WorldTransferOutcome> SubmitPortalInteractAsync(this WorldDirectory worlds, ulong connectionId, string targetWorldId, int portalTileX, int portalTileY) =>
        worlds.Travel.SubmitPortalInteractAsync(connectionId, targetWorldId, portalTileX, portalTileY);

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
