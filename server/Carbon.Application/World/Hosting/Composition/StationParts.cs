// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Caverns;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Persistence;
using Carbon.Application.World.SeaPlaces;
using Carbon.Application.World.Smelting;
using Carbon.Application.World.Storage;
using Carbon.Economy.Trading;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes traders, furnaces and chests of one world.</summary>
internal sealed class StationParts
{
    public StationParts(WorldBlueprint built)
    {
        // Read at each call: a reload of the game data swaps the configuration.
        int StageOf(ulong power) => built.Character.DerivedStats.Config.StagePower.GetEquivalentStage(power);
        this.SaveTurns = new FlushTurns();
        TraderBook traderBook = new(built.Ground.Entropy.TraderStockKey);
        TraderStockMessage traderStockMessage = new(traderBook, built.Ground.Outbound, built.Ground.Time);
        TraderCounter traderCounter = new(
            new TraderReach(built.Ground.LivingPlayers, built.Ground.NpcReach, built.Ground.Tables, built.Ground.Time, StageOf),
            traderBook, traderStockMessage, built.Ground.BagReplicator, built.Ground.Clock, built.Ground.Time, s => built.Character.Changes.MarkDirty(s));
        this.Trade = new TradeService(traderCounter, built.Character.BagLocks.IsBagLocked);
        this.TraderSales = new TraderSalesLedger(traderBook, built.Dependencies.TraderStock);
        FurnaceTiles furnaceTiles = new(built.Ground.ChunkWorld);
        FurnaceReach furnaceReach = new(built.Ground.LivingPlayers, built.Ground.ChunkWorld, built.Ground.BuildRights.Table, furnaceTiles);
        this.BurningFurnaces = new BurningFurnaces(built.Ground.ChunkWorld, built.Ground.Area, built.Ground.Outbound, built.Ground.DirtyChunks);
        this.FurnaceWatchers = new FurnaceWatchers(furnaceReach, furnaceTiles, built.Ground.Players, this.BurningFurnaces, built.Ground.Tables, built.Ground.Outbound, built.Dependencies.TickRate);
        FurnaceChanges furnaceChanges = new(this.FurnaceWatchers, built.Ground.DirtyChunks);
        this.FurnaceSpill = new(furnaceTiles, built.Ground.ChunkWorld, built.Creature.GroundLoot, built.Dependencies.TileSize, built.Ground.DirtyChunks);
        this.FurnaceRebuild = new FurnaceRebuild(built.Ground.ChunkWorld, this.BurningFurnaces, this.FurnaceSpill, built.Ground.Tables, built.Ground.DirtyChunks);
        this.FurnaceHand = new FurnaceHand(
            furnaceReach, this.FurnaceSpill, this.BurningFurnaces, furnaceChanges, built.Ground.Tables, built.Ground.BagReplicator, built.Character.BagExchanges.WithChunkLocked);
        this.FurnaceRound = new FurnaceRound(
            furnaceTiles, this.BurningFurnaces, furnaceChanges, this.FurnaceSpill, this.FurnaceWatchers, built.Ground.Tables, built.Dependencies.TickRate);
        this.Furnaces = new FurnaceService(this.FurnaceHand, this.FurnaceWatchers, built.Character.BagLocks)
        {
            Succeeded = command => built.Hand.CommandActs.TellCommand(in command),
        };
        ChestHalvesReader chestHalves = new(built.Ground.ChunkWorld);
        this.SeaLock = new SeaChestLock(chestHalves, built.Ground.Tables, built.Ground.Time);
        ChestAccess chestAccess = new(
            built.Ground.LivingPlayers, built.Ground.ChunkWorld, built.Ground.BuildRights.Table, chestHalves,
            [new CryptBossLock(built.Ground.Simulation, built.Ground.ActorsByNetworkId, built.Dependencies.TileSize, WorldLayers.Monster), this.SeaLock],
            built.Dependencies.WorldId);
        this.ChestWindows = new ChestWindows(
            built.Ground.Players, chestAccess, chestHalves, built.Ground.Outbound,
            new SeaChestOpenings(chestHalves, built.Character.PlayerDeeds));
        this.ChestContents = new ChestContents(built.Ground.ChunkWorld, chestHalves, this.ChestWindows, built.Ground.DirtyChunks.MarkTileDirty);
        this.ChestSpill = new ChestSpill(this.ChestContents, this.ChestWindows, chestHalves, built.Creature.GroundLoot, built.Dependencies.TileSize);
        this.VillageChests = new VillageChestStock(this.ChestContents, built.Ground.Tables, built.Ground.Entropy, built.Ground.Clock);
        NearbyChests nearby = new(
            this.ChestContents, this.ChestWindows, chestAccess, built.Ground.Simulation, built.Ground.ChunkWorld, built.Character.BagLocks, built.Dependencies.TileSize);
        this.NearbyGoods = new NearbyGoods(nearby, this.ChestContents, chestHalves, built.Ground.Tables, built.Character.BagExchanges.WithChunkLocked);
        this.StorageWatchers = new StorageWatchers(
            this.NearbyGoods, built.Ground.Players, built.Ground.Simulation, built.Dependencies.TileSize, built.Dependencies.TickRate, built.Ground.Outbound, built.Ground.Clock);
        this.ChestRound = new ChestRound(this.ChestSpill, this.StorageWatchers);
        ChestHand chestHand = new(
            chestAccess, this.ChestWindows, this.ChestContents, built.Ground.Tables, built.Ground.BagReplicator, built.Character.BagExchanges.WithChunkLocked);
        this.ChestQuickStack = new ChestQuickStack(
            built.Ground.LivingPlayers, nearby, this.ChestContents, chestHalves, built.Ground.Tables, built.Ground.BagReplicator, built.Character.BagExchanges.WithChunkLocked);
        this.Chests = new ChestService(
            this.ChestWindows, chestHand, this.ChestQuickStack, this.StorageWatchers, built.Character.BagLocks, built.Ground.Outbound)
        {
            Succeeded = command => built.Hand.CommandActs.TellCommand(in command),
        };
    }

    internal BurningFurnaces BurningFurnaces { get; }

    internal SeaChestLock SeaLock { get; }

    internal ChestContents ChestContents { get; }

    internal ChestQuickStack ChestQuickStack { get; }

    internal ChestRound ChestRound { get; }

    internal ChestService Chests { get; }

    internal ChestSpill ChestSpill { get; }

    internal ChestWindows ChestWindows { get; }

    internal NearbyGoods NearbyGoods { get; }

    internal StorageWatchers StorageWatchers { get; }

    internal VillageChestStock VillageChests { get; }

    internal FurnaceHand FurnaceHand { get; }

    internal FurnaceRebuild FurnaceRebuild { get; }

    internal FurnaceRound FurnaceRound { get; }

    internal FurnaceSpill FurnaceSpill { get; }

    internal FurnaceWatchers FurnaceWatchers { get; }

    internal FurnaceService Furnaces { get; }

    internal TradeService Trade { get; }

    internal TraderSalesLedger TraderSales { get; }

    /// <summary>Gets the turns every save of this world runs in.</summary>
    internal FlushTurns SaveTurns { get; }
}
