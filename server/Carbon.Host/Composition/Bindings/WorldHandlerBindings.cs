// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World;
using Carbon.Handlers.Bounties;
using Carbon.Handlers.Creative;
using Carbon.Handlers.Duels;
using Carbon.Handlers.Entities;
using Carbon.Handlers.Farming;
using Carbon.Handlers.Fishing;
using Carbon.Handlers.Harvest;
using Carbon.Handlers.Items;
using Carbon.Handlers.LuckyWheel;
using Carbon.Handlers.Maps;
using Carbon.Handlers.Pets;
using Carbon.Handlers.PlayerTrade;
using Carbon.Handlers.Progression;
using Carbon.Handlers.Quests;
using Carbon.Handlers.Rift;
using Carbon.Handlers.Seasons;
using Carbon.Handlers.Shrines;
using Carbon.Handlers.Sleep;
using Carbon.Handlers.Smelting;
using Carbon.Handlers.Storage;
using Carbon.Handlers.Survival;
using Carbon.Handlers.Tower;
using Carbon.Handlers.Traders;
using Carbon.Handlers.Treasure;
using Carbon.Host.Networking;
using Nalix.Hosting;

namespace Carbon.Host.Composition;

/// <summary>Maps what a player in a world reaches, each handler class over the one port it needs.</summary>
internal static class WorldHandlerBindings
{
    public static INetworkApplicationBuilder Map(
        INetworkApplicationBuilder builder, WorldPorts ports, WorldDirectory world, SessionTransportRegistry transportRegistry)
    {
        return builder
            .MapHandlers(() => new ChunkHandlers(ports.Chunks, ports.Farming, transportRegistry))
            .MapHandlers(() => new BuildingHandlers(ports.Building, ports.BuildRights, transportRegistry))
            .MapHandlers(() => new TravelHandlers(ports.Travel, transportRegistry, world.Operator, visibility: world))
            .MapHandlers(() => new MovementHandlers(ports.Input, transportRegistry))
            .MapHandlers(() => new ProgressionHandlers(ports.Progression, transportRegistry))
            .MapHandlers(() => new SurvivalHandlers(ports.Survival, transportRegistry))
            .MapHandlers(() => new InventoryHandlers(ports.Inventory, transportRegistry))
            .MapHandlers(() => new ForgeHandlers(ports.Forge, transportRegistry))
            .MapHandlers(() => new EnchantHandlers(ports.Forge, transportRegistry))
            .MapHandlers(() => new GemHandlers(ports.Forge, transportRegistry))
            .MapHandlers(() => new CreativeHandlers(ports.Creative, transportRegistry))
            .MapHandlers(() => new RiftHandlers(ports.Rift, transportRegistry))
            .MapHandlers(() => new TowerHandlers(ports.Tower, transportRegistry))
            .MapHandlers(() => new FishingHandlers(ports.Fishing, transportRegistry))
            .MapHandlers(() => new SleepHandlers(ports.Sleep, transportRegistry))
            .MapHandlers(() => new DuelHandlers(ports.Duels, transportRegistry))
            .MapHandlers(() => new BountyHandlers(ports.Bounties, transportRegistry))
            .MapHandlers(() => new PlayerTradeHandlers(ports.PlayerTrade, transportRegistry))
            .MapHandlers(() => new ChestHandlers(ports.Storage, transportRegistry))
            .MapHandlers(() => new FurnaceHandlers(ports.Smelting, transportRegistry))
            .MapHandlers(() => new TraderHandlers(ports.Trade, transportRegistry))
            .MapHandlers(() => new LuckyWheelHandlers(ports.LuckyWheel, transportRegistry))
            .MapHandlers(() => new HarvestHandlers(ports.Harvest, transportRegistry))
            .MapHandlers(() => new ShrineHandlers(ports.Shrines, transportRegistry))
            .MapHandlers(() => new FarmHandlers(ports.Farming, transportRegistry))
            .MapHandlers(() => new PetHandlers(ports.Pets, transportRegistry))
            .MapHandlers(() => new SeasonHandlers(ports.Seasons, transportRegistry))
            .MapHandlers(() => new QuestHandlers(ports.Quests, transportRegistry))
            .MapHandlers(() => new TreasureHandlers(ports.Treasure, transportRegistry));
    }
}
