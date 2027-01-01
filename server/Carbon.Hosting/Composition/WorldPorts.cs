// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Activities;
using Carbon.Abstractions.World.Building;
using Carbon.Abstractions.World.Commerce;
using Carbon.Abstractions.World.Players;
using Carbon.Abstractions.World.Travel;
using Carbon.Application.World;
using Carbon.Application.World.Hosting;

namespace Carbon.Hosting.Composition;

/// <summary>The feature ports of the worlds, one each: what a handler class takes instead of the worlds.</summary>
internal sealed class WorldPorts(WorldDirectory worlds)
{
    public IConnectionPort<IWorldSleepService> Sleep { get; } = Port<IWorldSleepService>(worlds, static world => world.SleepRequests);

    public IConnectionPort<IWorldFishingService> Fishing { get; } = Port<IWorldFishingService>(worlds, static world => world.FishingRequests);

    public IConnectionPort<IWorldTreasureService> Treasure { get; } = Port<IWorldTreasureService>(worlds, static world => world.TreasureRequests);

    public IConnectionPort<IWorldQuestService> Quests { get; } = Port<IWorldQuestService>(worlds, static world => world.QuestRequests);

    public IConnectionPort<IWorldSeasonService> Seasons { get; } = Port<IWorldSeasonService>(worlds, static world => world.SeasonRequests);

    public IConnectionPort<IWorldPetService> Pets { get; } = Port<IWorldPetService>(worlds, static world => world.PetStable);

    public IConnectionPort<IWorldFarmingService> Farming { get; } = Port<IWorldFarmingService>(worlds, static world => world.FarmRequests);

    public IConnectionPort<IWorldShrineService> Shrines { get; } = Port<IWorldShrineService>(worlds, static world => world.ShrineRequests);

    public IConnectionPort<IWorldHarvestService> Harvest { get; } = Port<IWorldHarvestService>(worlds, static world => world.Harvest);

    public IConnectionPort<IWorldLuckyWheelService> LuckyWheel { get; } = Port<IWorldLuckyWheelService>(worlds, static world => world.LuckyWheel);

    public IConnectionPort<IWorldTradeService> Trade { get; } = Port<IWorldTradeService>(worlds, static world => world.Trade);

    public IConnectionPort<IWorldSmeltingService> Smelting { get; } = Port<IWorldSmeltingService>(worlds, static world => world.Furnaces);

    public IConnectionPort<IWorldStorageService> Storage { get; } = Port<IWorldStorageService>(worlds, static world => world.Chests);

    public IConnectionPort<IWorldPlayerTradeService> PlayerTrade { get; } = Port<IWorldPlayerTradeService>(worlds, static world => world.PlayerTrade);

    public IConnectionPort<IWorldBountyService> Bounties { get; } = Port<IWorldBountyService>(worlds, static world => world.WorldBounties);

    public IConnectionPort<IWorldDuelService> Duels { get; } = Port<IWorldDuelService>(worlds, static world => world.Duels);

    public IConnectionPort<IWorldInventoryService> Inventory { get; } = Port<IWorldInventoryService>(worlds, static world => world.InventoryRequests);

    public IConnectionPort<IWorldForgeService> Forge { get; } = Port<IWorldForgeService>(worlds, static world => world.ForgeRequests);

    public IConnectionPort<IWorldCreativeService> Creative { get; } = Port<IWorldCreativeService>(worlds, static world => world.CreativeRequests);

    public IConnectionPort<IWorldInputService> Input { get; } = Port<IWorldInputService>(worlds, static world => world.InputRequests);

    public IConnectionPort<IWorldProgressionService> Progression { get; } = Port<IWorldProgressionService>(worlds, static world => world.ProgressionRequests);

    public IConnectionPort<IWorldBuildingService> Building { get; } = Port<IWorldBuildingService>(worlds, static world => world.BuildingRequests);

    public IConnectionPort<IWorldChunkService> Chunks { get; } = Port<IWorldChunkService>(worlds, static world => world.ChunkDeltas);

    /// <summary>Gets the build rights, which are the server's.</summary>
    public IWorldBuildRightsService BuildRights { get; } = worlds.BuildRights;

    /// <summary>Gets portals and waystones, which lead from world to world.</summary>
    public IWorldTravelService Travel { get; } = worlds.Travel;

    /// <summary>Gets the guild war, which is one for the server.</summary>
    public IWorldGuildWarService GuildWars { get; } = worlds.GuildWarDesk;

    /// <summary>Gets survival, which takes a player who wakes out of a dungeon to another world.</summary>
    public IWorldSurvivalService Survival { get; } = worlds.SurvivalRequests;

    /// <summary>Gets the party rift, which is one for the server.</summary>
    public IWorldRiftService Rift { get; } = worlds.RiftRequests;

    /// <summary>Gets the challenge tower, which is one for the server.</summary>
    public IWorldTowerService Tower { get; } = worlds.TowerRequests;

    private static ConnectionPort<TPort> Port<TPort>(WorldDirectory worlds, Func<WorldFeatures, TPort> select)
        where TPort : class => new(worlds.Sessions, select);
}
