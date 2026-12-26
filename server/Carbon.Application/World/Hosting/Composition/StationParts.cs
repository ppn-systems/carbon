// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Caverns;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Smelting;
using Carbon.Application.World.Storage;
using Carbon.Application.World.Treasure;
using Carbon.Economy.Trading;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes traders, furnaces and chests of one world.</summary>
internal sealed class StationParts
{
    public StationParts(WorldBlueprint built)
    {
        // Read at each call: a reload of the game data swaps the configuration.
        int StageOf(ulong power) => built.Character.ProgressionService.Config.StagePower.GetEquivalentStage(power);
        this.TreasureLedger = new TreasureHuntLedger(built.Gate, built.Dependencies.TreasureStore);
        this.SaveTurns = new Persistence.FlushTurns();
        TraderBook traderBook = new(built.Ground.Entropy.TraderStockKey);
        TraderStockMessage traderStockMessage = new(traderBook, built.Ground.Outbound, built.Ground.Time);
        TraderCounter traderCounter = new(
            new TraderReach(built.Ground.LivingPlayers, built.Ground.NpcReach, built.Ground.Tables, built.Ground.Time, StageOf),
            traderBook, traderStockMessage, built.Ground.BagReplicator, built.Ground.Clock, built.Ground.Time, s => built.Character.Changes.MarkDirty(s));
        this.Trade = new TradeService(traderCounter, built.Character.BagLocks.IsBagLocked);
        this.TraderSales = new TraderSalesLedger(traderBook, built.Dependencies.TraderStock);
        FurnaceTiles furnaceTiles = new(built.Ground.ChunkWorld);
        FurnaceReach furnaceReach = new(built.Ground.LivingPlayers, built.Ground.ChunkWorld, built.Ground.BuildRights.Table, furnaceTiles, built.Dependencies.TileSize);
        this.BurningFurnaces = new BurningFurnaces(built.Ground.ChunkWorld, built.Ground.Area, built.Ground.Outbound, built.Ground.Flusher);
        this.FurnaceWatchers = new FurnaceWatchers(furnaceReach, furnaceTiles, built.Ground.Players, this.BurningFurnaces, built.Ground.Tables, built.Ground.Outbound, built.Dependencies.TickRate);
        FurnaceChanges furnaceChanges = new(this.FurnaceWatchers, built.Ground.Flusher);
        this.FurnaceSpill = new(furnaceTiles, built.Ground.ChunkWorld, built.Creature.GroundLoot, built.Dependencies.TileSize, built.Ground.Flusher);
        this.FurnaceRebuild = new FurnaceRebuild(built.Ground.ChunkWorld, this.BurningFurnaces, this.FurnaceSpill, built.Ground.Tables, built.Ground.Flusher);
        this.FurnaceHand = new FurnaceHand(
            furnaceReach, this.FurnaceSpill, this.BurningFurnaces, furnaceChanges, built.Ground.Tables, built.Ground.BagReplicator, built.Character.BagExchanges.WithChunkLocked);
        this.FurnaceRound = new FurnaceRound(
            furnaceTiles, this.BurningFurnaces, furnaceChanges, this.FurnaceSpill, this.FurnaceWatchers, built.Ground.Tables, built.Dependencies.TickRate);
        this.Furnaces = new FurnaceService(this.FurnaceHand, this.FurnaceWatchers, built.Character.BagLocks)
        {
            Succeeded = command => built.Hand.Acts.TellCommand(in command),
        };
        ChestHalvesReader chestHalves = new(built.Ground.ChunkWorld);
        ChestAccess chestAccess = new(
            built.Ground.LivingPlayers, built.Ground.ChunkWorld, built.Ground.BuildRights.Table, chestHalves,
            new CryptBossLock(built.Ground.Simulation, built.Ground.ActorsByNetworkId, built.Dependencies.TileSize, WorldLayers.Monster),
            built.Dependencies.WorldId, built.Dependencies.TileSize);
        this.ChestWindows = new ChestWindows(built.Ground.Players, chestAccess, chestHalves, built.Ground.Outbound);
        this.ChestContents = new ChestContents(built.Ground.ChunkWorld, chestHalves, this.ChestWindows, built.Ground.Flusher.MarkTileDirty);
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
            Succeeded = command => built.Hand.Acts.TellCommand(in command),
        };
    }

    internal BurningFurnaces BurningFurnaces { get; }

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

    internal TreasureHuntLedger TreasureLedger { get; }

    /// <summary>Gets the turns every save of this world runs in.</summary>
    internal Persistence.FlushTurns SaveTurns { get; }
}
