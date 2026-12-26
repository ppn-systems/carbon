// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Actors;
using Carbon.Application.World.Bounties;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Defence;
using Carbon.Application.World.Pets;
using Carbon.Application.World.Replication;
using Carbon.Contracts.Common;
using Carbon.Maps.Settlements.Buildings;
using Carbon.Maps.Settlements;
using System;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes villages, seasons and bounties of one world.</summary>
internal sealed class SettlementParts
{
    public SettlementParts(WorldBlueprint built)
    {
        this.LateStructureCompletion = new();
        Action<int, int> structureRemoved = built.Station.Chests.OnStructureRemovedLocked;
        structureRemoved += built.Station.FurnaceSpill.OnStructureRemovedLocked;
        built.Creature.Construction.SetStructureLifecycleCallbacks(structureRemoved, (tileX, tileY, kind) => this.LateStructureCompletion.Value.OnCompletedLocked(tileX, tileY, kind));
        this.Defence = new DefenceGrounds(built.Ground.ChunkWorld, built.Creature.Construction.Permissions, built.Ground.Flusher.MarkTileDirty, built.Creature.Construction.Catalog.Rules.Defence);
        built.Creature.Construction.Grounds = this.Defence;
        VillageMaterializer villages = new(built.Ground.ChunkWorld, VillageBuildingCatalog.LoadEmbedded(built.Creature.Construction.Catalog), built.Creature.Construction.Catalog);
        this.VillageSites = new VillageSiteBuilder(
            built.Ground.ChunkWorld, villages, built.Ground.Flusher.DirtyChunks, (tx, ty, role, sx, sy, seeded) => built.Station.Chests.SeedVillageChestLocked(tx, ty, role, sx, sy, seeded));
        this.VillagerRest = new VillagerRest(built.Ground.Simulation, built.Ground.ChunkWorld, built.Dependencies.TileSize);
        this.VillagerSpawner = new VillagerSpawner(
            built.Ground.Simulation, built.Ground.ActorsByNetworkId, built.Ground.Ids, built.Ground.Npcs, this.VillagerRest, built.Dependencies.TileSize, new VillagerBody(AuthoritativeWorld.DefaultEntityRadius, WorldLayers.Npc, built.Dependencies.TickRate));
        VillagerPlacer villagerPlacer = new(built.Ground.ChunkWorld, built.Ground.ActorsByNetworkId, built.Dependencies.TileSize);
        VillagerStaffing villagerStaffing = new(villagerPlacer, this.VillagerSpawner);
        VillagePopulation villagePopulation = new(built.Ground.ChunkWorld, this.VillageSites, villagerPlacer, this.VillagerSpawner, built.Dependencies.TileSize);
        SkyhavenPopulation skyhaven = new(villagerStaffing);
        this.Wanderer = new WanderingTraderService(built.Ground.Entropy.WanderingTraderKey, built.Ground.Players, built.Ground.Simulation, this.VillageSites, villagerStaffing, built.Dependencies.WorldKind == WorldKind.Overworld ? built.Ground.Generator.Landmarks : null, built.Ground.Tables, built.Ground.Outbound, built.Ground.Time, built.Dependencies.TileSize);
        this.Seasons = new Seasons.SeasonService(built.Ground.Players, built.Ground.Simulation, villagerStaffing, built.Ground.Traits.IsTown && !built.Ground.Traits.IsWar, built.Ground.Tables, built.Ground.Outbound, built.Ground.BagReplicator, built.Ground.Time, built.Ground.Shared.SeasonSwitch,
            built.Gate, built.Ground.Entropy, built.Creature.GroundLoot, built.Character.Codex, built.Dependencies.TickRate, built.Ground.Clock, built.Character.Changes);
        this.CavePortals = new Carbon.Maps.Caverns.CavePortalStreamer(built.Ground.ChunkWorld, built.Treasure.Crypts.SeedCavernChestLocked);
        this.Population = new WorldPopulation(villagePopulation, this.CavePortals, built.Ground.Flusher, built.Dependencies.TileSize);
        BountyProgressBook? bountyBook = built.Ground.Shared.Bounties?.Progress;
        BountyToday bountyToday = new(built.Ground.Clock, built.Dependencies.TickRate);
        BountyNotices bountyNotices = new(built.Ground.Outbound, built.Ground.Clock);
        BountyGoldCap bountyGoldCap = new(built.Ground.Tables, built.Character.ProgressionService);
        BountyPayment bountyPayment = new(
            built.Ground.RewardDelivery, built.Ground.Tables, bountyGoldCap, built.Character.Chat, built.Character.BagLocks,
            new BountyRewardDrop(built.Ground.Simulation, built.Creature.GroundLoot),
            new BountyClaimAftermath(bountyNotices, built.Character.AchievementRecorder, built.Character.Changes));
        this.WorldBounties = new BountyBoardService(
            built.Gate, built.Ground.Players, bountyBook, bountyToday, bountyGoldCap, built.Ground.Commands, built.Ground.Logger);
        this.BountyCommands = new BountyCommands(
            built.Gate, built.Ground.Players, bountyBook,
            new BountyBoardReach(built.Ground.Simulation, built.Ground.ChunkWorld, built.Dependencies.TileSize), bountyPayment, bountyNotices);
        this.BountyKills = new BountyKillCounter(bountyBook, bountyNotices);
        this.BountyArrivals = new BountyArrivals(bountyBook, built.Ground.Players, bountyToday, built.Ground.Logger);
        if (built.Ground.Traits.IsTown && !built.Ground.Traits.IsWar)
        {
            skyhaven.Populate();
        }
        this.PetIdentities = new Pets.PetIdentities(built.Creature.MonsterIdByArchetype, built.Creature.CreatureCatalog, built.Creature.CreatureContent.Pets);
        this.Replication = new AoiReplicator(built.Ground.Simulation, built.Ground.Outbound, built.Dependencies.TileSize * 24f, AuthoritativeWorld.DefaultEntityRadius, new SpawnIdentityLookup(built.Ground.Players, built.Ground.ActorsByNetworkId, new LootSpawnIdentity(built.Creature.LyingLoot, built.Ground.Tables, built.Ground.Clock, built.Ground.Players.GetNetworkIdOfCharacter, built.Dependencies.TickRate), built.Hand.Projectiles, built.Ground.Tables, this.PetIdentities.TryResolve).Resolve);
        built.Creature.LateReplication.Set(this.Replication);
        built.Creature.Creatures.Spawner.ViewHalfExtent = this.Replication.ViewRadius + SpatialAoiTracker.DefaultExitMargin;
    }

    internal BountyArrivals BountyArrivals { get; }

    internal BountyCommands BountyCommands { get; }

    internal BountyKillCounter BountyKills { get; }

    internal Carbon.Maps.Caverns.CavePortalStreamer CavePortals { get; }

    internal DefenceGrounds Defence { get; }

    internal Late<Construction.StructureCompletion> LateStructureCompletion { get; }

    internal PetIdentities PetIdentities { get; }

    internal WorldPopulation Population { get; }

    internal AoiReplicator Replication { get; }

    internal Seasons.SeasonService Seasons { get; }

    internal VillageSiteBuilder VillageSites { get; }

    internal VillagerRest VillagerRest { get; }

    internal VillagerSpawner VillagerSpawner { get; }

    internal WanderingTraderService Wanderer { get; }

    internal BountyBoardService WorldBounties { get; }
}
