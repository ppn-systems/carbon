// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Sinks;
using Carbon.Application.World.Actions;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Admin;
using Carbon.Application.World.Arenas;
using Carbon.Application.World.Auction;
using Carbon.Application.World.Bouts;
using Carbon.Application.World.Combat;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Construction;
using Carbon.Application.World.Death;
using Carbon.Application.World.Defence;
using Carbon.Application.World.Duels;
using Carbon.Application.World.Farming;
using Carbon.Application.World.FastTravel;
using Carbon.Application.World.Fishing;
using Carbon.Application.World.LuckyWheel;
using Carbon.Application.World.Mail;
using Carbon.Application.World.Monsters;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Pairs;
using Carbon.Application.World.Pets;
using Carbon.Application.World.PlayerTrade;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Application.World.Projectiles;
using Carbon.Application.World.Props;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Rift;
using Carbon.Application.World.Seasons;
using Carbon.Application.World.Shrines;
using Carbon.Application.World.Smelting;
using Carbon.Application.World.StatusEffects;
using Carbon.Application.World.Storage;
using Carbon.Application.World.Tower;
using Carbon.Application.World.Treasure;
using Carbon.Application.World.War;
using Carbon.Application.World.Water;
using Carbon.Application.World.Weather;
using Carbon.Application.World.WorldBoss;
using Carbon.Application.World.WorldChat;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Hosting;

/// <summary>
/// The finished parts of one world, one property each and no method. The composition fills it; only the tick order reads
/// it, so it never becomes a place to look services up.
/// </summary>
internal sealed class WorldFeatures
{
    public required WorldTickClock Clock { get; init; }

    public required OutboundTickBuffer Outbound { get; init; }

    public required IWorldOutboundSink OutboundSink { get; init; }

    public required PlayerRegistry Players { get; init; }

    public required WorldSimulation Simulation { get; init; }

    public required WorldBounds Bounds { get; init; }

    public required PlayerMoveInputs MoveInputs { get; init; }

    public required WorldCommandQueue Commands { get; init; }

    public required WorldCommandExecutor CommandExecutor { get; init; }

    public required TradeService Trade { get; init; }

    public required WanderingTraderService Wanderer { get; init; }

    public required SeasonService Seasons { get; init; }

    public required LuckyWheelService LuckyWheel { get; init; }

    public required FurnaceService Furnaces { get; init; }

    public required ChestService Chests { get; init; }

    public required GuildVaultWorldService GuildVault { get; init; }

    public required AuctionWorldService Auction { get; init; }

    public required MailWorldService Mail { get; init; }

    public required PlayerTradeService PlayerTrade { get; init; }

    public required DuelService Duels { get; init; }

    public required WarfieldService Warfield { get; init; }

    public required WorldChatService Chat { get; init; }

    public required WorldAdminService Admin { get; init; }

    public required PlayerPreparationStep Preparation { get; init; }

    public required LunarEventStep LunarEvents { get; init; }

    public required WeatherService Weather { get; init; }

    public required NightState Night { get; init; }

    public required MonsterWatch MonsterWatch { get; init; }

    public required VillagerRest VillagerRest { get; init; }

    public required StatusPulseService StatusPulses { get; init; }

    public required SurvivalService Survival { get; init; }

    public required PlayerDeathService Death { get; init; }

    public required BoutService Bouts { get; init; }

    public required OxygenService Oxygen { get; init; }

    public required MonsterSpawnService MonsterSpawns { get; init; }

    public required MapStudy MapStudy { get; init; }

    public required HuntStep Hunts { get; init; }

    public required PrizeDrop Prizes { get; init; }

    public required BaseDefenceService BaseDefence { get; init; }

    public required WorldBossService WorldBoss { get; init; }

    public required ProjectileService Projectiles { get; init; }

    public required ProjectileImpactService ProjectileImpacts { get; init; }

    public required PlayerAttackStep PlayerAttacks { get; init; }

    public required PetStep Pets { get; init; }

    public required BuildingService Building { get; init; }

    public required DoorService Doors { get; init; }

    public required MonsterSiegeService Siege { get; init; }

    public required MonsterBlowReactions Blows { get; init; }

    public required DespawnStep Despawns { get; init; }

    public required FishingLines Fishing { get; init; }

    public required TowerService Tower { get; init; }

    public required RiftService Rift { get; init; }

    public required RiftPayoutStep RiftPayouts { get; init; }

    public required PropRegrowthService PropRegrowth { get; init; }

    public required PlayerObservationStep Observation { get; init; }

    public required ShrineService Shrines { get; init; }

    public required LingerService Linger { get; init; }

    public required AoiReplicator Replication { get; init; }

    public required PowerAwardService Power { get; init; }

    public required FastTravelService FastTravel { get; init; }

    public required WorldLifecycleEventBuffer LifecycleEvents { get; init; }

    public required ArenaGrounds Arenas { get; init; }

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
}
