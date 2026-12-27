// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Caverns;
using Carbon.Application.World.Treasure;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes treasure and cavern crypts of one world.</summary>
internal sealed class TreasureParts
{
    public TreasureParts(WorldBlueprint built)
    {
        Treasure.HuntingGround huntingGround = new(built.Dependencies.WorldKind, built.Dependencies.WorldId, built.Dependencies.TileSize);
        Treasure.TreasureStatuses treasureStatuses = new(built.Ground.Outbound, built.Ground.Tables);
        Treasure.TreasureRolls treasureRolls = new(built.Ground.Entropy, built.Ground.Clock);
        this.TreasureGuards = new Treasure.TreasureGuards(built.Ground.Simulation, built.Ground.ActorsByNetworkId);
        this.Hunts = new Treasure.RunningHunts(this.TreasureGuards, treasureStatuses, built.Character.TreasureLedger, huntingGround, treasureRolls);
        this.HuntFlush = new Treasure.HuntFlush(built.Gate, built.Station.SaveTurns, built.Character.TreasureLedger, built.Ground.Logger);
        this.HuntLoads = new Treasure.HuntLoads(built.Gate, built.Ground.Players, built.Character.TreasureLedger, this.Hunts, treasureStatuses, huntingGround, built.Ground.Logger);
        this.MapStudy = new Treasure.MapStudy(
            built.Ground.Players, built.Character.BagLocks, built.Ground.Tables, new Treasure.SiteSearches(built.Ground.ChunkWorld, built.Creature.Creatures, treasureRolls, built.Ground.Clock, built.Dependencies.Frequency, built.Dependencies.TickRate),
            new Treasure.UsedMaps(built.Ground.BagReplicator, built.Character.Changes), this.Hunts, treasureStatuses);
        this.MapUse = new Treasure.MapUse(huntingGround, built.Ground.Tables, built.Ground.Simulation, built.Character.BagLocks, this.Hunts, this.MapStudy, treasureStatuses);
        Treasure.TreasureDig dig = new(
            built.Ground.Simulation, built.Character.BagLocks, built.Ground.Clock,
            new Treasure.GuardRaising(built.Ground.Simulation, built.Creature.Creatures, built.Creature.CreatureCatalog, treasureRolls, this.TreasureGuards, huntingGround),
            treasureStatuses, huntingGround, built.Dependencies.TickRate);
        this.TreasureRequests = new Treasure.TreasureRequests(built.Gate, built.Ground.Players, built.Ground.Simulation, built.Ground.Tables, this.Hunts, dig, built.Ground.Commands);
        this.Prize = new Treasure.TreasurePrize(built.Character.TreasureLedger, built.Character.BagLocks, built.Character.PlayerDeeds, this.HuntFlush);
        this.HuntStep = new Treasure.HuntStep(
            built.Ground.Players, built.Ground.Simulation, built.Ground.Tables, this.Hunts, dig,
            new Treasure.GuardWatch(built.Ground.Simulation, this.TreasureGuards, this.Prize, treasureStatuses, huntingGround, built.Ground.Clock, built.Dependencies.TickRate));
        Treasure.TreasureLoot treasureLoot = new(built.Creature.GroundLoot, built.Ground.Tables, built.Ground.Clock, built.Dependencies.TickRate);
        this.PrizeDrop = new Treasure.PrizeDrop(built.Character.TreasureLedger, built.Ground.Tables, treasureRolls, built.Ground.Players, treasureLoot, huntingGround, treasureStatuses);
        this.MapSources = new Treasure.MapSources(built.Ground.Tables, treasureRolls, built.Ground.PartyShare, built.Creature.Creatures, treasureLoot, huntingGround);
        MineStrength mineStrength = new(built.Ground.ChunkWorld);
        this.CryptFill = new CryptChestFill(
            this.MapSources, built.Ground.Tables, built.Ground.Time, built.Station.ChestContents, built.Ground.Entropy, built.Ground.Clock,
            mineStrength);
        this.MinerCaches = new MinerCacheRefill(
            built.Ground.Tables, built.Ground.Time, built.Ground.ChunkWorld, built.Station.ChestContents,
            new MinerCacheFill(
                built.Ground.Tables, built.Ground.Time, built.Station.ChestContents, built.Ground.Entropy, built.Ground.Clock, mineStrength),
            built.Ground.Players, built.Ground.Simulation);
        this.CryptRefill = new CryptRefill(
            built.Creature.MonsterIdByArchetype,
            built.Ground.Tables,
            built.Ground.Time,
            built.Ground.ChunkWorld,
            built.Station.ChestContents,
            this.CryptFill,
            new CryptRefillNews(built.Ground.Players, built.Ground.Simulation, built.Character.Chat, built.Dependencies.TileSize));
    }

    internal CryptChestFill CryptFill { get; }

    internal MinerCacheRefill MinerCaches { get; }

    internal CryptRefill CryptRefill { get; }

    internal HuntFlush HuntFlush { get; }

    internal HuntLoads HuntLoads { get; }

    internal HuntStep HuntStep { get; }

    internal RunningHunts Hunts { get; }

    internal MapSources MapSources { get; }

    internal MapStudy MapStudy { get; }

    internal MapUse MapUse { get; }

    internal TreasurePrize Prize { get; }

    internal PrizeDrop PrizeDrop { get; }

    internal TreasureGuards TreasureGuards { get; }

    internal TreasureRequests TreasureRequests { get; }
}
