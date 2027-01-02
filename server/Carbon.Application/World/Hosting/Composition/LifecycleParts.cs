// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core.Persistence;
using Carbon.Application.World.Players.Departure;
using Carbon.Application.World.Players.Linger;
using Carbon.Application.World.Players.Steps;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes saves, reload and leaving of one world.</summary>
internal sealed class LifecycleParts
{
    public LifecycleParts(WorldBlueprint built)
    {
        this.Saves = SavesOf(built, out SaveSoon soon);
        built.Character.LateSaves.Set(soon);
        this.Reload = new WorldReload(
            new RulesReload(built.Ground.Tables, built.Character.EnchantHooks, built.Character.ArchetypeByMonsterId, built.Ground.Shared.TowerLedger),
            new CharacterReload(built.Character.Needs, built.Ground.Tables, built.Ground.Players, built.Character.DerivedStats),
            new ConditionReload(built.Character.StatusEffects, built.Character.MonsterHits, built.Hand.Stamina),
            new LandReload(built.Ground.ChunkWorld, built.Ground.Tables, built.Ground.CodexMetadata, built.Creature.CreatureCatalog));
        built.Environment.WorldBossSearch?.PrepareSites();
        this.MoveInputs = new PlayerMoveInputs(built.Ground.Players);
        this.Night = new Weather.NightState(
            built.Ground.Environment, built.Ground.Clock, built.Dependencies.TickRate, built.Creature.Creatures, built.Ground.LifecycleEvents, built.Dependencies.WorldId, () => built.Ground.Shared.LifecycleObserver.OrNull is not null);
        this.KeptClock = new(
            built.Gate, built.Dependencies.WorldClocks, built.Dependencies.WorldId,
            new Persistence.WorldState.ClockedSky(
                built.Ground.Environment, built.Ground.Clock, built.Dependencies.TickRate, built.Environment.WeatherSchedule,
                this.Night));
        this.Flush = new Persistence.WorldFlush(
            built.Gate, built.Ground.Shared.TowerLedger, this.Saves,
            new Persistence.LateSavers(built.Ground.Shared.Bounties?.Progress, built.Character.CodexSaver, this.KeptClock),
            built.Arena.Warfield, built.Ground.Logger);
        this.Record = new DepartureRecord(built.Environment.Rest, built.Ground.Cooldowns, built.Ground.CooldownLedger, built.Character.SaveQueue, built.Character.Owed, built.Dependencies.TickRate, built.Ground.Time);
        ConnectionRelease release = new(built.Building.Orders, built.Station.FurnaceWatchers, built.Station.ChestWindows, built.Station.StorageWatchers, built.Settlement.Replication, built.Ground.ChunkWorld);
        this.Departure = new PlayerDepartureService(
            built.Ground.Players, built.Character.PlayerTrade, built.Defence.Duels, this.Record,
            new DepartureCleanup(built.Arena.Warfield, built.Treasure.MapStudy, new DepartingHunt(built.Treasure.Hunts, built.Treasure.Prize), built.Settlement.BountyArrivals, built.Character.CodexSaver, built.Pet.PetSpawner, built.Conflict.Spectators), release, built.Ground.Simulation);
        this.Linger = new LingerService(
            built.Ground.Players, new LingerDetach(built.Character.PlayerTrade, built.Defence.Duels, built.Environment.Rest, built.Environment.Meals, built.Ground.Simulation, release, built.Ground.ChunkWorld), this.Departure,
            !built.Ground.Traits.IsArena && !built.Ground.Traits.IsWar, built.Dependencies.TickRate, built.Ground.Clock);
        this.TransferExit = new PlayerTransferExit(
            built.Ground.Players, built.Field.Travel, built.Defence.Duels, built.Ground.Simulation, this.Departure, this.Record, new ArenaAbandon(built.Arena.WayHome, built.Arena.Tower.Fates, built.Arena.Rift.Exits));
        Persistence.WorldState.ChunkDeltaImport chunks = new(
            built.Dependencies.WorldId, built.Ground.ChunkWorld, built.Ground.Clock, built.Station.FurnaceRebuild,
            built.Station.ChestContents, built.Building.Doorways, built.Ground.Logger);
        this.StoreHydration = new Persistence.WorldStoreHydration(
            built.Ground.ChunkDeltaStore, built.Gate, built.Station.TraderSales, built.Field.Fields, chunks,
            built.Settlement.Population, built.Defence.RaidRecovery);
        this.TransferredPlayerFlush = new Persistence.Characters.TransferredPlayerFlush(
            built.Gate, built.Character.Owed, built.Treasure.HuntFlush, built.Arena.Rift.Saves, this.Saves,
            built.Ground.Shared.Bounties?.Progress, built.Character.CodexSaver);
        this.CavePortals = new Caverns.CavePortalLookup(
            built.Gate, built.Ground.Generator, built.Ground.Players, built.Ground.ChunkWorld, built.Ground.Simulation);
        // Under the lock no tick is left: nothing is won any more (the prize), then the duels end so that the final flush
        // saves restored players, and only then the lingering leave.
        this.PendingCommandDrain = new PendingCommandDrain(
            built.Gate,
            [
                built.Ground.Commands, built.Station.Trade, built.Station.Furnaces, built.Station.Chests,
                built.Field.Handovers.GuildVault, built.Field.Handovers.Auction, built.Field.Handovers.Mail,
                built.Character.PlayerTrade, built.Treasure.Prize, built.Defence.Duels, built.Arena.Warfield, this.Linger,
                built.Environment.LuckyWheel, built.Arena.Tower.Keeper, built.Character.Chat, built.Command.Admin,
            ]);
        this.DebugStaging = new WorldDebugStaging(
            built.Gate,
            new DebugStart(
                built.Dependencies.TileSize, built.Ground.ChunkWorld, built.Ground.Generator, built.Ground.DebugArrival,
                hour => built.Ground.Environment.SetTimeOfDayHours(hour, built.Ground.Clock.CurrentTick, built.Dependencies.TickRate)),
            new DebugScenery(
                built.Ground.ChunkWorld, built.Hand.PropScenes,
                new DebugFurnace(built.Ground.ChunkWorld, built.Ground.Tables, built.Station.FurnaceRebuild), built.Field.Fields,
                built.Settlement.VillagerSpawner),
            built.Ground.Shared);
    }

    internal Caverns.CavePortalLookup CavePortals { get; }

    internal WorldDebugStaging DebugStaging { get; }

    internal PlayerDepartureService Departure { get; }

    internal Persistence.WorldFlush Flush { get; }

    internal Persistence.WorldState.KeptClock KeptClock { get; }

    internal Players.Linger.LingerService Linger { get; }

    internal PlayerMoveInputs MoveInputs { get; }

    internal Weather.NightState Night { get; }

    internal PendingCommandDrain PendingCommandDrain { get; }

    internal DepartureRecord Record { get; }

    internal WorldReload Reload { get; }

    internal Persistence.WorldSaveService Saves { get; }

    internal Persistence.WorldStoreHydration StoreHydration { get; }

    internal PlayerTransferExit TransferExit { get; }

    internal Persistence.Characters.TransferredPlayerFlush TransferredPlayerFlush { get; }

    // The order of a save and the two that run it in the world's save turn.
    private static Persistence.WorldSaveService SavesOf(WorldBlueprint built, out SaveSoon soon)
    {
        Persistence.Handover.BagsWithOwed bags = new(
            built.Ground.Players, built.Character.SaveQueue, built.Ground.Flusher, built.Character.Owed, built.Ground.Clock);
        Persistence.WorldSaveOrder order = new(
            built.Gate, built.Station.TraderSales,
            new(built.Station.TraderSales, built.Character.Earnings, bags, built.Character.Exchanges, built.Character.Owed),
            new(
                built.Gate, built.Character.TreasureLedger, built.Arena.Rift.Saves, built.Character.SaveQueue, built.Character.Exchanges, built.Ground.Flusher,
                built.Ground.ChunkRows),
            bags);
        soon = new(built.Gate, built.Station.SaveTurns, order.SaveAsync, built.Ground.Logger);
        return new(built.Gate, built.Station.SaveTurns, order, built.Character.Owed, built.Ground.CharacterRows);
    }
}
