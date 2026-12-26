// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes saves, reload and leaving of one world.</summary>
internal sealed class LifecycleParts
{
    public LifecycleParts(WorldBlueprint built)
    {

        this.Saves = new Persistence.WorldSaveService(
            built.Gate, built.Ground.Players, built.Station.TraderSales, built.Station.TreasureLedger, built.Character.SaveQueue, built.Character.Exchanges, built.Ground.Flusher, built.Ground.Shared.Bounties?.Progress, built.Character.CodexSaver, built.Ground.Shared.TowerLedger, built.Arena.Rift.Saves, built.Character.Owed, built.Ground.Clock,
            built.Arena.Warfield,
            built.Ground.Logger);
        built.Character.LateSaves.Set(this.Saves);

        this.Reload = new WorldReload(
            built.Ground.Tables, built.Character.EnchantHooks, built.Character.ArchetypeByMonsterId, built.Character.Needs, built.Ground.Players, built.Character.ProgressionService, built.Character.StatusEffects, built.Character.MonsterHits,
            built.Hand.Stamina, built.Ground.ChunkWorld, built.Hand.PropRegrowth, built.Ground.CodexMetadata, built.Creature.CreatureCatalog);
        built.Environment.WorldBossSearch?.PrepareSites();
        this.MoveInputs = new PlayerMoveInputs(built.Ground.Players);
        this.Night = new Weather.NightState(
            built.Ground.Environment, built.Ground.Clock, built.Dependencies.TickRate, built.Creature.Creatures, built.Ground.LifecycleEvents, built.Dependencies.WorldId, () => built.Ground.Shared.LifecycleObserver.OrNull is not null);
        this.Record = new DepartureRecord(built.Environment.Rest, built.Ground.Cooldowns, built.Ground.CooldownLedger, built.Character.SaveQueue, built.Character.Owed, built.Dependencies.TickRate, built.Ground.Time);
        ConnectionRelease release = new(built.Building.Orders, built.Station.FurnaceWatchers, built.Station.ChestWindows, built.Station.StorageWatchers, built.Settlement.Replication, built.Ground.ChunkWorld);
        this.Departure = new PlayerDepartureService(
            built.Ground.Players, built.Character.PlayerTrade, built.Defence.Duels, this.Record,
            new DepartureCleanup(built.Arena.Warfield, built.Treasure.MapStudy, built.Treasure.Hunts, built.Treasure.Prize, built.Settlement.BountyArrivals, built.Character.CodexSaver, built.Pet.PetSpawner), release, built.Ground.Simulation);
        this.Linger = new LingerService(
            built.Ground.Players, new LingerDetach(built.Character.PlayerTrade, built.Defence.Duels, built.Environment.Rest, built.Environment.Meals, built.Ground.Simulation, release, built.Ground.ChunkWorld), this.Departure,
            !built.Ground.Traits.IsArena && !built.Ground.Traits.IsWar, built.Dependencies.TickRate, built.Ground.Clock);
        this.TransferExit = new PlayerTransferExit(
            built.Ground.Players, built.Field.Travel, built.Defence.Duels, built.Ground.Simulation, this.Departure, this.Record, new ArenaAbandon(built.Arena.Arenas, built.Arena.Tower.Fates, built.Arena.Rift.Exits));
    }

    internal PlayerDepartureService Departure { get; }

    internal Players.LingerService Linger { get; }

    internal PlayerMoveInputs MoveInputs { get; }

    internal Weather.NightState Night { get; }

    internal DepartureRecord Record { get; }

    internal WorldReload Reload { get; }

    internal Persistence.WorldSaveService Saves { get; }

    internal PlayerTransferExit TransferExit { get; }
}
