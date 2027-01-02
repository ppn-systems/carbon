// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Auction;
using Carbon.Abstractions.Mail;
using Carbon.Abstractions.Social.Vault;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Lifecycle;
using Carbon.Abstractions.World.Sinks;
using Carbon.Application.Data.Stores.World;
using Carbon.Application.World.Blasts;
using Carbon.Application.World.Actions;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Admin;
using Carbon.Application.World.Arenas;
using Carbon.Application.World.Bounties;
using Carbon.Application.World.Caverns;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Combat.Damage;
using Carbon.Application.World.Combat.Projectiles;
using Carbon.Application.World.Combat.Pulses;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Construction;
using Carbon.Application.World.Construction.Damage;
using Carbon.Application.World.Construction.Doors;
using Carbon.Application.World.Construction.Jobs;
using Carbon.Application.World.Construction.Placement;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Persistence;
using Carbon.Application.World.Core.Spatial;
using Carbon.Application.World.Core.Text;
using Carbon.Application.World.Core.Time;
using Carbon.Application.World.Creative;
using Carbon.Application.World.Death;
using Carbon.Application.World.Deeds;
using Carbon.Application.World.Defence;
using Carbon.Application.World.Duels;
using Carbon.Application.World.Farming;
using Carbon.Application.World.Farming.Harvesting;
using Carbon.Application.World.FastTravel;
using Carbon.Application.World.Fishing;
using Carbon.Application.World.Grounds;
using Carbon.Application.World.Hosting.Composition;
using Carbon.Application.World.Loot;
using Carbon.Application.World.LuckyWheel;
using Carbon.Application.World.Monsters;
using Carbon.Application.World.Mounts;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Pairs;
using Carbon.Application.World.Parties;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Persistence.Characters;
using Carbon.Application.World.Persistence.Handover;
using Carbon.Application.World.Persistence.WorldState;
using Carbon.Application.World.Pets;
using Carbon.Application.World.Pets.Taming;
using Carbon.Application.World.PlayerTrade;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Departure;
using Carbon.Application.World.Players.Economy;
using Carbon.Application.World.Players.Entry;
using Carbon.Application.World.Players.Joining;
using Carbon.Application.World.Players.Linger;
using Carbon.Application.World.Players.Steps;
using Carbon.Application.World.Progression;
using Carbon.Application.World.Projectiles;
using Carbon.Application.World.Props;
using Carbon.Application.World.Quests;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Visibility;
using Carbon.Application.World.Rift;
using Carbon.Application.World.Rift.Offers;
using Carbon.Application.World.Rift.Rewards;
using Carbon.Application.World.Rift.Runs;
using Carbon.Application.World.Seasons;
using Carbon.Application.World.Shrines;
using Carbon.Application.World.Siege;
using Carbon.Application.World.Smelting;
using Carbon.Application.World.Stamina;
using Carbon.Application.World.StatusEffects;
using Carbon.Application.World.Storage;
using Carbon.Application.World.Tower;
using Carbon.Application.World.Treasure;
using Carbon.Application.World.Treasure.Hunts;
using Carbon.Application.World.Treasure.Maps;
using Carbon.Application.World.Treasure.Rewards;
using Carbon.Application.World.War.Arena;
using Carbon.Application.World.War.Diplomacy;
using Carbon.Application.World.Water;
using Carbon.Application.World.Weather;
using Carbon.Application.World.WorldBoss;
using Carbon.Application.World.WorldBoss.Rewards;
using Carbon.Application.World.WorldBoss.Spawning;
using Carbon.Application.World.WorldChat;
using Carbon.Creatures;
using Carbon.Creatures.Definitions;
using Carbon.Maps.Building;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.Hosting;

/// <summary>
/// The finished parts of one world, one property each and no method. The composition fills it; the tick order, the ports of
/// the world and the directory that crosses worlds read it, so it never becomes a place to look services up.
/// </summary>
internal sealed class WorldFeatures
{
    public required WorldTickClock Clock { get; init; }
    public required OutboundTickBuffer Outbound { get; init; }
    public required WorldSinks Sinks { get; init; }
    public required PlayerRegistry Players { get; init; }
    public required WorldSimulation Simulation { get; init; }
    public required WorldBounds Bounds { get; init; }
    public required PlayerMoveInputs MoveInputs { get; init; }
    public required WorldCommandQueue Commands { get; init; }
    public required WorldCommandExecutor CommandExecutor { get; init; }
    public required TradeService Trade { get; init; }
    public required WanderingTraderService Wanderer { get; init; }
    public required SeasonStep SeasonStep { get; init; }

    public required SeasonNews SeasonNews { get; init; }

    public required SeasonNow SeasonNow { get; init; }

    public required FestivalKeeper? FestivalKeeper { get; init; }

    public required FestivalExchange FestivalExchange { get; init; }

    public required TokenDrop TokenDrop { get; init; }
    public required LuckyWheelQueue LuckyWheel { get; init; }
    public required FurnaceService Furnaces { get; init; }
    public required FurnaceRound FurnaceRound { get; init; }
    public required ChestService Chests { get; init; }
    public required ChestRound ChestRound { get; init; }
    public required ChestContents ChestContents { get; init; }
    public required ChestWindows ChestWindows { get; init; }
    public required ChestQuickStack ChestQuickStack { get; init; }
    public required HandoverSteps<GuildVaultTicket> GuildVault { get; init; }
    public required HandoverSteps<AuctionTicket> Auction { get; init; }
    public required HandoverSteps<MailTicket> Mail { get; init; }
    public required PlayerTradeService PlayerTrade { get; init; }
    public required DuelService Duels { get; init; }

    public required DuelRounds DuelRounds { get; init; }

    public required PlayerTradeWatch TradeWatch { get; init; }
    public required WarfieldService Warfield { get; init; }
    public required WorldChatService Chat { get; init; }
    public required WorldAdminService Admin { get; init; }

    public required AdminReads AdminReads { get; init; }
    public required PlayerPreparationStep Preparation { get; init; }
    public required LunarEventStep LunarEvents { get; init; }
    public required WeatherSchedule WeatherSchedule { get; init; }

    public required RainOnFire RainOnFire { get; init; }

    public required LightningStep Lightning { get; init; }

    public required BlastStep Blasts { get; init; }

    public required Rain Rain { get; init; }

    public required Treasure.Hunts.TreasureGuards TreasureGuards { get; init; }
    public required NightState Night { get; init; }
    public required MonsterWatch MonsterWatch { get; init; }
    public required VillagerRest VillagerRest { get; init; }
    public required StatusPulses StatusPulses { get; init; }
    public required BagSpoilage Spoilage { get; init; }

    public required SurvivalEvents SurvivalEvents { get; init; }
    public required PlayerDeath Death { get; init; }
    public required BoutStrike BoutStrikes { get; init; }
    public required OxygenService Oxygen { get; init; }

    /// <summary>Gets the one that follows (ADR-231); only the land under the mines has it.</summary>
    public required Monsters.Stalking.StalkingStep? Stalking { get; init; }
    public required MonsterBirths MonsterBirths { get; init; }

    public required MonsterCries MonsterCries { get; init; }

    public required AttackAnnouncements AttackAnnouncements { get; init; }
    public required MapStudy MapStudy { get; init; }
    public required HuntStep Hunts { get; init; }
    public required PrizeDrop Prizes { get; init; }
    public required TreasurePrize Prize { get; init; }
    public required RaidRound BaseDefence { get; init; }
    public required WorldBossService? WorldBoss { get; init; }
    public required WorldBossFight BossFight { get; init; }
    public required WorldBossAnnouncements WorldBossAnnouncements { get; init; }
    public required WorldBossClaimService WorldBossClaims { get; init; }
    public required WorldBossStatusSender WorldBossStatus { get; init; }
    public required WorldBossCall? WorldBossCall { get; init; }
    public required ProjectileService Projectiles { get; init; }
    public required ShotImpacts ProjectileImpacts { get; init; }
    public required PlayerAttackStep PlayerAttacks { get; init; }
    public required PetStep Pets { get; init; }
    public required BuildJobSteps BuildJobs { get; init; }
    public required DoorRound DoorRound { get; init; }
    public required Doorways Doorways { get; init; }
    public required MonsterSiege Siege { get; init; }
    public required DespawnStep Despawns { get; init; }
    public required FishingLines Fishing { get; init; }
    public required TowerKeeperService TowerKeeper { get; init; }
    public required TowerService? Tower { get; init; }
    public required TowerAdmission? TowerAdmission { get; init; }
    public required RiftKeeperDesk RiftDesk { get; init; }
    public required RiftService? Rift { get; init; }
    public required RiftAdmission? RiftAdmission { get; init; }
    public required Composition.RiftOfferParts? RiftOffers { get; init; }
    public required RiftWaves? RiftWaves { get; init; }
    public required RiftLedger RiftLedger { get; init; }
    public required RiftProgressSaves? RiftSaves { get; init; }
    public required RiftPayoutStep RiftPayouts { get; init; }
    public required PropRegrowth PropRegrowth { get; init; }

    public required PropDebugScenes PropScenes { get; init; }
    public required PlayerUpkeepStep Upkeep { get; init; }
    public required PlayerObservationStep Observation { get; init; }
    public required ShrineService Shrines { get; init; }

    /// <summary>Gets the soaks in hot springs (ADR-213).</summary>
    public required Springs.SpringSoaking Springs { get; init; }
    public required LingerService Linger { get; init; }
    public required AoiReplicator Replication { get; init; }

    public required TickChanges TickChanges { get; init; }
    public required PowerAwardService Power { get; init; }
    public required JourneyDepartures JourneyDepartures { get; init; }
    public required JourneyPreparations Journeys { get; init; }
    public required JourneyWatch JourneyWatch { get; init; }
    public required TravelWeariness TravelWeariness { get; init; }
    public required BalloonArrivals BalloonArrivals { get; init; }
    public required TravelPlaces TravelPlaces { get; init; }
    public required StationAccess StationAccess { get; init; }
    public required WorldLifecycleEventBuffer LifecycleEvents { get; init; }
    public required ArenaMonsters ArenaMonsters { get; init; }

    public required ArenaWayHome WayHome { get; init; }
    public required ArenaDispatch ArenaDispatch { get; init; }
    public required ChatInvitations Invitations { get; init; }
    public required NoticeBoard Notices { get; init; }
    public required ushort TickRate { get; init; }

    /// <summary>Gets the harvest saving of the farm, in a world with fields.</summary>
    public HarvestSavePace? HarvestSaves { get; init; }

    /// <summary>Gets who hears of players; the host hands it in after the world is built.</summary>
    public required Func<IPlayerPresenceObserver?> Presence { get; init; }

    /// <summary>Gets who hears of the world's events; the host may hand it in after the world is built.</summary>
    public required Func<IWorldLifecycleObserver?> LifecycleObserver { get; init; }

    // What the ports of the world read and no step of a tick does.
    public required AchievementRecorder AchievementRecorder { get; init; }
    public required Dictionary<ulong, NpcActorProfile> ActorsByNetworkId { get; init; }
    public required PlayerAdmissionService Admission { get; init; }

    public required PlayerResumeService Resume { get; init; }

    public required HandoverParts Handovers { get; init; }
    public required MonsterAggro Aggro { get; init; }
    public required BagLocks BagLocks { get; init; }
    public BuildPermissionStore? BuildPermissionStore { get; init; }
    public required BurningFurnaces BurningFurnaces { get; init; }
    public required SeasonRequests SeasonRequests { get; init; }

    public required FarmRequests FarmRequests { get; init; }

    public required ShrineRequests ShrineRequests { get; init; }

    public required FishingRequests FishingRequests { get; init; }

    public required Sleep.SleepRequests SleepRequests { get; init; }

    public required Sleep.SleepWatch SleepWatch { get; init; }

    public required Needs.PlayerRest Rest { get; init; }

    public required Needs.RestNews RestNews { get; init; }

    /// <summary>Gets who of the world lies abed and who is falling asleep.</summary>
    public required Sleep.Sleepers Sleepers { get; init; }

    public required Sleep.WorldNight NightSlept { get; init; }

    public required Inventory.InventoryRequests InventoryRequests { get; init; }

    public required Inventory.Forge.ForgeRequests ForgeRequests { get; init; }

    public required Creative.CreativeRequests CreativeRequests { get; init; }

    public required Players.Steps.PlayerInputs InputRequests { get; init; }

    public required Progression.ProgressionRequests ProgressionRequests { get; init; }

    public required Death.SurvivalRequests SurvivalRequests { get; init; }

    public required Construction.BuildingRequests BuildingRequests { get; init; }

    public required Construction.Permissions.BuildRightsRequests BuildRightsRequests { get; init; }

    public required FastTravel.WaystoneRequests WaystoneRequests { get; init; }
    public required Persistence.Characters.CharacterChanges Changes { get; init; }
    public required CharacterWriteLedger CharacterWrites { get; init; }
    public required Carbon.Application.Data.Stores.World.ChunkDeltaStore ChunkDeltaStore { get; init; }
    public required Replication.Chunks.ChunkDeltaServer ChunkDeltas { get; init; }
    public required ChunkWorld2D ChunkWorld { get; init; }
    public required CodexDiscoveries Codex { get; init; }
    public required CodexLoader CodexLoader { get; init; }
    public required CodexSaver CodexSaver { get; init; }
    public required MonsterDamage MonsterDamage { get; init; }
    public required Entity[] CombatHitScratch { get; init; }
    public required ConstructionEngine Construction { get; init; }
    public required PlacementRequests Placements { get; init; }
    public required StructureRequests Structures { get; init; }
    public required DoorRequests DoorRequests { get; init; }
    public required StructureStrikes Strikes { get; init; }
    public required CreativeBuilding CreativeBuilding { get; init; }
    public required CreativeFlight CreativeFlight { get; init; }
    public required CreativeHand CreativeHand { get; init; }
    public required CreativeModes CreativeModes { get; init; }
    public required CreatureSystems Creatures { get; init; }
    public required CryptChestFill CryptFill { get; init; }

    public required MinerCacheRefill MinerCaches { get; init; }

    public Outposts.OutpostGarrisons? Outposts { get; init; }

    public Outposts.OutpostPlaces? OutpostPlaces { get; init; }

    public SeaPlaces.SeaWatches? SeaWatches { get; init; }

    /// <summary>Gets the packs the motherlodes call.</summary>
    public required MotherlodePacks MotherlodePacks { get; init; }

    /// <summary>Gets what the great rocks hold.</summary>
    public required GreatRocks GreatRocks { get; init; }

    /// <summary>Gets the coming back of the motherlodes.</summary>
    public required MotherlodeRegrowth MotherlodeRegrowth { get; init; }

    public required CryptRefill CryptRefill { get; init; }
    public required Combat.Damage.PlayerDamage Damage { get; init; }
    public required Combat.Kills.MonsterDeath Deaths { get; init; }
    public required Combat.Damage.MonsterStrikes MonsterStrikes { get; init; }

    public required Combat.RecentHurters Hurters { get; init; }
    public required DebugArrival DebugArrival { get; init; }
    public required DefenceGrounds Defence { get; init; }
    public required PlayerDepartureService Departure { get; init; }
    public required Duels.DuelTable DuelTable { get; init; }
    public required Inventory.Slots.HotbarSelection HotbarSelection { get; init; }
    public required Inventory.Slots.SlotArrangement SlotArrangement { get; init; }
    public required Inventory.Slots.ItemDrop ItemDrop { get; init; }
    public required Inventory.Forge.CraftWork CraftWork { get; init; }
    public required Inventory.Forge.EnhanceWork EnhanceWork { get; init; }
    public required Inventory.Forge.RepairWork RepairWork { get; init; }
    public required Enchanting.EnchantWork EnchantWork { get; init; }
    public required Sockets.SocketWork SocketWork { get; init; }

    /// <summary>Gets the work that drills sockets (ADR-197).</summary>
    public required Sockets.DrillWork DrillWork { get; init; }
    public required WorldEnvironmentState Environment { get; init; }
    public FarmFields? Fields { get; init; }
    public required ChunkRows ChunkRows { get; init; }

    public required WorldPersistenceFlusher Flusher { get; init; }

    /// <summary>Gets the chunks changed since the last save took them.</summary>
    public required Core.Persistence.DirtyChunks DirtyChunks { get; init; }
    public required FurnaceHand FurnaceHand { get; init; }
    public required FurnaceRebuild FurnaceRebuild { get; init; }
    public required FurnaceWatchers FurnaceWatchers { get; init; }
    public required IWorldGenerator Generator { get; init; }
    public required GroundLootService GroundLoot { get; init; }

    public required GroundLootBook LyingLoot { get; init; }
    public required Props.HarvestRequests Harvest { get; init; }
    public required HuntFlush HuntFlush { get; init; }
    public required ILogger Logger { get; init; }
    public required MapSources MapSources { get; init; }
    public required NeedsService Needs { get; init; }
    public required Persistence.Handover.OwedCharacters Owed { get; init; }
    public required PartyVitals PartyVitals { get; init; }
    public required CharacterExchanges Exchanges { get; init; }
    public required CharacterSaveHolds SaveHolds { get; init; }
    public required CharacterSaveQueue SaveQueue { get; init; }
    public required PetStable PetStable { get; init; }
    public required WorldPopulation Population { get; init; }
    public required DerivedStats DerivedStats { get; init; }
    public required SkillTrainingService SkillTraining { get; init; }
    public required QuestStoredBest QuestBest { get; init; }
    public required QuestGoals QuestGoals { get; init; }
    public required QuestChoices QuestChoices { get; init; }

    public required QuestRequests QuestRequests { get; init; }
    public required RaidRecovery RaidRecovery { get; init; }
    public required DepartureRecord Record { get; init; }
    public required WorldReload Reload { get; init; }
    public required Combat.Damage.HitPay HitPay { get; init; }

    public required Combat.Kills.KillPay KillPay { get; init; }
    public required Death.DeathNotice DeathNotice { get; init; }
    public required RunningHunts RunningHunts { get; init; }
    public required SaplingPlanting Saplings { get; init; }
    public required Persistence.WorldSaveService Saves { get; init; }
    public required Persistence.WorldFlush Flush { get; init; }
    public required Persistence.WorldStoreHydration StoreHydration { get; init; }

    public required Persistence.WorldState.KeptClock KeptClock { get; init; }
    public required Persistence.Characters.TransferredPlayerFlush TransferredPlayerFlush { get; init; }
    public required Caverns.CavePortalLookup CavePortals { get; init; }
    public required PendingCommandDrain PendingCommandDrain { get; init; }
    public required WorldDebugStaging DebugStaging { get; init; }
    public required Hosting.SharedWorldState Shared { get; init; }
    public required ShutdownDoors ShutdownDoors { get; init; }
    public required StaminaService Stamina { get; init; }
    public required StatusEffectService StatusEffects { get; init; }
    public required Quests.StoredBests StoredBests { get; init; }
    public required WorldTables Tables { get; init; }
    public required PlayerTradeTable TradeTable { get; init; }
    public required TraderSalesLedger TraderSales { get; init; }
    public required WorldTraits Traits { get; init; }
    public required PlayerTransferExit TransferExit { get; init; }
    public required TravelRules Travel { get; init; }
    public required TreasureRequests TreasureRequests { get; init; }
    public required WarReadiness WarReadiness { get; init; }
    public required BountyProgressBook? BountyBook { get; init; }
    public required BountyKillCounter BountyKills { get; init; }
    public required BountyBoardService WorldBounties { get; init; }

    public required MonsterCatalog CreatureCatalog { get; init; }

    public required VillagerSpawner VillagerSpawner { get; init; }

    public required TameClaims TameClaims { get; init; }

    public required PetIdentities PetIdentities { get; init; }

    public required NetworkIds Ids { get; init; }

    public required GroundLootPickupService LootPickup { get; init; }

    public required MountService Mounts { get; init; }
}
