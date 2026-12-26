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
        TraderBook traderBook = new(built.Ground.Entropy.TraderStockKey);
        TraderStockMessage traderStockMessage = new(traderBook, built.Ground.Outbound, built.Ground.Time);
        TraderCounter traderCounter = new(
            new TraderReach(built.Ground.LivingPlayers, built.Ground.ActorsByNetworkId, built.Ground.NpcReach, built.Ground.Tables, built.Ground.Time, StageOf),
            traderBook, traderStockMessage, built.Ground.BagReplicator, built.Ground.Clock, built.Ground.Time, s => built.Character.Changes.MarkDirty(s));
        this.Trade = new TradeService(traderCounter, built.Character.BagLocks.IsBagLocked);
        this.TraderSales = new TraderSalesLedger(traderBook, built.Dependencies.TraderStock);
        ushort furnaceTickRate = built.Dependencies.TickRate == 0 ? (ushort)30 : built.Dependencies.TickRate;
        FurnaceTiles furnaceTiles = new(built.Ground.ChunkWorld);
        FurnaceReach furnaceReach = new(built.Ground.LivingPlayers, built.Ground.Simulation, built.Ground.ChunkWorld, built.Creature.Construction.Permissions, furnaceTiles, built.Dependencies.TileSize);
        this.BurningFurnaces = new BurningFurnaces(built.Ground.ChunkWorld, built.Ground.Area, built.Ground.Outbound, built.Ground.Flusher);
        this.FurnaceWatchers = new FurnaceWatchers(furnaceReach, furnaceTiles, built.Ground.Players, this.BurningFurnaces, built.Ground.Tables, built.Ground.Outbound, furnaceTickRate);
        FurnaceChanges furnaceChanges = new(this.FurnaceWatchers, built.Ground.Flusher);
        this.FurnaceSpill = new(furnaceTiles, built.Ground.ChunkWorld, built.Creature.GroundLoot, built.Dependencies.TileSize, built.Ground.Flusher);
        this.FurnaceRebuild = new FurnaceRebuild(built.Ground.ChunkWorld, this.BurningFurnaces, this.FurnaceSpill, built.Ground.Tables, built.Ground.Flusher);
        this.FurnaceHand = new FurnaceHand(
            furnaceReach, this.FurnaceSpill, this.BurningFurnaces, furnaceChanges, built.Ground.Tables, built.Ground.BagReplicator, built.Character.BagExchanges.WithChunkLocked);
        this.FurnaceRound = new FurnaceRound(
            furnaceTiles, this.BurningFurnaces, furnaceChanges, this.FurnaceSpill, this.FurnaceWatchers, built.Ground.Tables, furnaceTickRate);
        this.Furnaces = new FurnaceService(this.FurnaceHand, this.FurnaceWatchers, built.Character.BagLocks)
        {
            Succeeded = command => built.Hand.Acts.TellCommand(in command),
        };
        this.Chests = new ChestService(
            built.Ground.Players,
            built.Ground.LivingPlayers,
            built.Ground.Simulation,
            built.Ground.ChunkWorld,
            built.Creature.Construction.Permissions,
            built.Dependencies.TileSize,
            built.Dependencies.TickRate,
            built.Ground.Tables,
            built.Ground.Outbound,
            built.Ground.BagReplicator,
            built.Creature.GroundLoot,
            built.Ground.Flusher.MarkTileDirty,
            built.Character.BagExchanges.WithChunkLocked,
            built.Character.BagLocks.IsBagLocked,
            built.Ground.Entropy,
            built.Ground.Clock,
            new CryptBossLock(built.Ground.Simulation, built.Ground.ActorsByNetworkId, built.Dependencies.TileSize, WorldLayers.Monster).IsLocked,
            built.Dependencies.WorldId)
        {
            Succeeded = command => built.Hand.Acts.TellCommand(in command),
        };
    }

    internal BurningFurnaces BurningFurnaces { get; }

    internal ChestService Chests { get; }

    internal FurnaceHand FurnaceHand { get; }

    internal FurnaceRebuild FurnaceRebuild { get; }

    internal FurnaceRound FurnaceRound { get; }

    internal FurnaceSpill FurnaceSpill { get; }

    internal FurnaceWatchers FurnaceWatchers { get; }

    internal FurnaceService Furnaces { get; }

    internal TradeService Trade { get; }

    internal TraderSalesLedger TraderSales { get; }

    internal TreasureHuntLedger TreasureLedger { get; }
}
