// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Actors;
using Carbon.Application.World.Bounties;
using Carbon.Application.World.Caverns;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Spatial;
using Carbon.Application.World.Grounds;
using Carbon.Application.World.Pets;
using Carbon.Application.World.Replication.Visibility;
using Carbon.Application.World.Seasons;
using Carbon.Contracts.Common.Worlds;
using Carbon.Maps.Landmarks.Villages;
using Carbon.Maps.Settlements.Buildings;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes villages, seasons and bounties of one world.</summary>
internal sealed class SettlementParts
{
    public SettlementParts(WorldBlueprint built)
    {
        this.Defence = new DefenceGrounds(built.Ground.ChunkWorld, built.Ground.BuildRights.Table, built.Ground.DirtyChunks.MarkTileDirty, built.Dependencies.StructureCatalog.Rules.Defence);
        VillageMaterializer villages = new(built.Ground.ChunkWorld, VillageBuildingCatalog.LoadEmbedded(built.Dependencies.StructureCatalog), built.Dependencies.StructureCatalog);
        this.VillageSites = new VillageSiteBuilder(
            built.Ground.ChunkWorld, villages, built.Ground.DirtyChunks.Keys, (tx, ty, role, sx, sy, seeded) => built.Station.VillageChests.SeedLocked(tx, ty, role, sx, sy, seeded));
        this.VillagerRest = new VillagerRest(built.Ground.Simulation, built.Ground.ChunkWorld, built.Dependencies.TileSize);
        this.VillagerSpawner = new VillagerSpawner(
            built.Ground.Simulation, built.Ground.ActorsByNetworkId, built.Ground.Ids, built.Ground.Npcs, this.VillagerRest, built.Dependencies.TileSize, new VillagerBody(WorldDefaults.DefaultEntityRadius, WorldLayers.Npc, built.Dependencies.TickRate));
        VillagerPlacer villagerPlacer = new(built.Ground.ChunkWorld, built.Ground.ActorsByNetworkId, built.Dependencies.TileSize);
        VillagerStaffing villagerStaffing = new(villagerPlacer, this.VillagerSpawner);
        VillagePopulation villagePopulation = new(built.Ground.ChunkWorld, this.VillageSites, villagerPlacer, this.VillagerSpawner, built.Dependencies.TileSize);
        SkyhavenPopulation skyhaven = new(villagerStaffing);
        this.Wanderer = new WanderingTraderService(
            built.Ground.Players, built.Ground.Simulation,
            new WanderingVisits(
                built.Ground.Entropy.WanderingTraderKey,
                built.Dependencies.WorldKind == WorldKind.Overworld ? built.Ground.Generator.Landmarks : null, built.Ground.Tables),
            new WanderingStall(this.VillageSites, villagerStaffing), new WanderingNews(built.Ground.Outbound), built.Ground.Time,
            built.Dependencies.TileSize);
        SeasonNow seasonNow = new(built.Ground.Tables, built.Ground.Shared.SeasonSwitch, built.Ground.Time);
        this.SeasonNow = seasonNow;
        this.SeasonNews = new(seasonNow, built.Ground.Players, built.Ground.Shared.SeasonSwitch, built.Ground.Outbound);
        this.FestivalKeeper = built.Ground.Traits.IsTown && !built.Ground.Traits.IsWar
            ? new FestivalKeeper(built.Ground.Tables, villagerStaffing, built.Ground.NpcReach)
            : null;
        this.SeasonStep = new(seasonNow, this.FestivalKeeper, this.SeasonNews);
        this.FestivalExchange = new(
            built.Ground.Players, seasonNow, built.Ground.Tables, this.FestivalKeeper, built.Ground.BagReplicator, built.Character.Codex,
            built.Character.Changes);
        this.TokenDrop = new(
            seasonNow, built.Ground.Tables, built.Ground.Entropy, built.Creature.GroundLoot, built.Ground.Clock, built.Dependencies.TickRate);
        InnStaffing inns = new(built.Ground.ChunkWorld, villagerStaffing);
        LighthouseStaffing lighthouses = new(villagerStaffing);
        RuinChests ruins = new(built.Ground.ChunkWorld, built.Station.ChestContents, built.Treasure.MinerCaches);
        this.Sites = new Carbon.Maps.Landmarks.GeneratedSiteStreamer(
            built.Ground.ChunkWorld, built.Treasure.CryptFill.SeedLocked, built.Treasure.MinerCaches.OnCacheLocked,
            (kind, site) =>
            {
                inns.OnPlaceRaised(kind, site);
                lighthouses.OnPlaceRaised(kind, site);
                ruins.OnPlaceRaised(kind, site);
            });
        this.Population = new WorldPopulation(
            villagePopulation, this.Sites, built.Ground.DirtyChunks, built.Dependencies.TileSize);
        BountyProgressBook? bountyBook = built.Ground.Shared.Bounties?.Progress;
        BountyToday bountyToday = new(built.Ground.Clock, built.Dependencies.TickRate);
        BountyGoldCap bountyGoldCap = new(built.Ground.Tables, built.Character.DerivedStats);
        BountyPayment bountyPayment = new(
            built.Ground.RewardDelivery, built.Ground.Tables, bountyGoldCap, built.Character.Chat, built.Character.BagLocks,
            new BountyRewardDrop(built.Ground.Simulation, built.Creature.GroundLoot),
            new BountyClaimAftermath(
                built.Character.Chat, built.Character.PlayerDeeds, built.Character.Changes, built.Character.SkillTraining,
                built.Ground.Time));
        this.WorldBounties = new BountyBoardService(
            built.Gate, built.Ground.Players, bountyBook, bountyToday, bountyGoldCap, built.Ground.Commands, built.Ground.Logger);
        this.BountyCommands = new BountyCommands(
            built.Gate, built.Ground.Players, bountyBook,
            new BountyBoardReach(built.Ground.Simulation, built.Ground.ChunkWorld), bountyPayment, built.Character.Chat);
        this.BountyKills = new BountyKillCounter(bountyBook, built.Character.Chat);
        this.BountyArrivals = new BountyArrivals(bountyBook, built.Ground.Players, bountyToday, built.Ground.Logger);
        if (built.Ground.Traits.IsTown && !built.Ground.Traits.IsWar)
        {
            skyhaven.Populate();
        }
        this.PetIdentities = new Pets.PetIdentities(built.Creature.MonsterIdByArchetype, built.Creature.CreatureCatalog, built.Creature.CreatureContent.Pets);
        EntityPicture picture = new(built.Ground.Simulation, WorldDefaults.DefaultEntityRadius, new SpawnIdentityLookup(built.Ground.Players, built.Ground.ActorsByNetworkId, new LootSpawnIdentity(built.Creature.LyingLoot, built.Ground.Tables, built.Ground.Clock, built.Ground.Players.GetNetworkIdOfCharacter, built.Dependencies.TickRate), built.Hand.Projectiles, built.Ground.Tables, this.PetIdentities.TryResolve).Resolve);
        this.TickChanges = new TickChanges(built.Ground.Simulation, picture);
        this.Replication = new AoiReplicator(built.Ground.Simulation, built.Ground.Outbound, built.Ground.Visibility, picture, this.TickChanges, new ShotSides(built.Hand.Projectiles, built.Ground.Players));
        built.Creature.LateReplication.Set(this.Replication);
        built.Creature.Creatures.Spawner.ViewHalfExtent = this.Replication.ViewRadius + SpatialAoiTracker.DefaultExitMargin;
    }

    internal BountyArrivals BountyArrivals { get; }

    internal BountyCommands BountyCommands { get; }

    internal BountyKillCounter BountyKills { get; }

    internal Carbon.Maps.Landmarks.GeneratedSiteStreamer Sites { get; }

    internal DefenceGrounds Defence { get; }

    internal PetIdentities PetIdentities { get; }

    internal WorldPopulation Population { get; }

    internal AoiReplicator Replication { get; }

    internal TickChanges TickChanges { get; }

    internal FestivalExchange FestivalExchange { get; }

    internal FestivalKeeper? FestivalKeeper { get; }

    internal SeasonNews SeasonNews { get; }

    internal SeasonNow SeasonNow { get; }

    internal SeasonStep SeasonStep { get; }

    internal TokenDrop TokenDrop { get; }

    internal VillageSiteBuilder VillageSites { get; }

    internal VillagerRest VillagerRest { get; }

    internal VillagerSpawner VillagerSpawner { get; }

    internal WanderingTraderService Wanderer { get; }

    internal BountyBoardService WorldBounties { get; }
}
