// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce;
using Carbon.Application.World;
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
        world.Features.Cast.TryFishingCast(connectionId, tileX, tileY);

    public static OpStatus TryFishingReel(this AuthoritativeWorld world, ulong connectionId) => world.Features.Reel.TryFishingReel(connectionId);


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
