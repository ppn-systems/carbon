// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Fishing;
using Carbon.Application.World.LuckyWheel;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Weather;
using Carbon.Contracts.Common.Worlds;
using Carbon.Application.World.WorldBoss;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes weather, world bosses, fishing and survival of one world.</summary>
internal sealed class EnvironmentParts
{
    public EnvironmentParts(WorldBlueprint built)
    {

        // ADR-111: the features that are classes of their own.
        this.LuckyWheel = new LuckyWheel.LuckyWheelQueue(new LuckyWheel.LuckyWheelSpin(
            built.Ground.LivingPlayers, built.Character.BagLocks, built.Ground.Tables,
            new LuckyWheel.FortuneTellerReach(built.Ground.NpcReach),
            new LuckyWheel.LuckyWheelDraws(built.Ground.Entropy, built.Ground.Clock),
            new LuckyWheel.LuckyWheelAward(built.Ground.BagReplicator, built.Ground.RewardDelivery, built.Character.Changes)));
        this.BossFight = new(
            built.Ground.Simulation, built.Ground.Clock, built.Dependencies.TickRate, built.Dependencies.SingleplayerMode);
        this.BossGround = new(this.BossFight, built.Dependencies.StructureCatalog, built.Ground.Tables, built.Dependencies.TileSize);
        this.WorldBossAnnouncements = new(built.Gate, built.Ground.Players, built.Ground.Notices, built.Ground.Shared.EveryWorld);
        WorldBossSpoils spoils = new(this.BossFight, built.Ground.Shared.BossClaims, built.Ground.Time, built.Character.DerivedStats, built.Creature.Creatures,
            built.Creature.CreatureCatalog);
        this.BossEnd = new(this.BossFight, spoils, built.Ground.Simulation, built.Ground.ActorsByNetworkId, this.WorldBossAnnouncements, built.Ground.Tables);
        this.WorldBossStatus = new(this.BossFight, built.Ground.Players, built.Ground.Simulation, built.Ground.Outbound, built.Ground.Tables, built.Ground.Time);
        WorldBossShare share = new(
            built.Ground.Entropy, built.Ground.Clock, built.Ground.Simulation,
            new WorldBossShareItems(built.Ground.RewardDelivery, built.Creature.GroundLoot, built.Ground.Tables, built.Ground.Clock, built.Dependencies.TickRate),
            built.Ground.RewardDelivery,
            new WorldBossShareDeeds(
                built.Character.PlayerDeeds, built.Character.Power, built.Character.DerivedStats,
                new BossKindCredit(built.Character.Codex, built.Settlement.BountyKills), built.Character.Changes,
                built.Character.TrainingTrim),
            this.BossFight);
        bool overworld = built.Dependencies.WorldKind == WorldKind.Overworld;
        this.WorldBossClaims = new(
            built.Ground.Shared.BossClaims, built.Ground.Players, built.Ground.Tables, built.Ground.Time,
            new WorldBossPayability(
                built.Ground.Simulation, built.Character.BagLocks, built.Character.DerivedStats, built.Character.Chat,
                !built.Ground.Traits.IsArena && !built.Ground.Traits.IsWar),
            share, overworld);
        if (overworld)
        {
            this.WorldBossSearch = new(built.Ground.ChunkWorld, built.Ground.Entropy, built.Ground.Tables, built.Dependencies.TileSize);
            WorldBossHerald herald = new(
                this.BossFight, this.WorldBossAnnouncements, built.Ground.Entropy, built.Creature.CreatureCatalog, built.Dependencies.TileSize);
            WorldBossSchedule schedule = new(this.BossFight, this.WorldBossSearch, herald, built.Ground.Logger);
            WorldBossHornBag bag = new(
                built.Ground.Players, built.Ground.Tables, built.Ground.BagReplicator, built.Character.Changes, built.Character.BagLocks,
                this.WorldBossAnnouncements);
            this.WorldBossCall = new(
                built.Ground.Tables, this.BossFight, schedule,
                new WorldBossSpotSearch(built.Ground.ChunkWorld, built.Ground.Entropy, built.Ground.Tables, built.Dependencies.TileSize),
                herald,
                bag,
                built.Ground.Time);
            this.WorldBoss = new(
                built.Ground.Tables, this.BossFight, schedule,
                new WorldBossOpening(
                    this.BossFight, bag,
                    new WorldBossRaise(
                        new WorldBossLevel(built.Ground.Players, built.Character.DerivedStats), built.Ground.Simulation,
                        built.Creature.Creatures, built.Creature.CreatureCatalog, built.Character.StatusEffects, this.BossFight,
                        built.Dependencies.TileSize)),
                new WorldBossHold(
                    this.BossFight, built.Ground.Simulation, built.Ground.ActorsByNetworkId, built.Ground.Area, built.Ground.Outbound, built.Ground.Players,
                    built.Dependencies.TileSize),
                this.BossEnd, built.Ground.Time);
        }

        this.BossHorn = new(
            built.Ground.Simulation, built.Ground.ChunkWorld, built.Creature.CreatureContent.Spawning.VillageSafeMarginTiles,
            built.Dependencies.TileSize, this.WorldBossCall, this.WorldBossAnnouncements, built.Dependencies.SingleplayerMode);
        this.WeatherSchedule = new(
            built.Dependencies.Weather, built.Ground.Entropy, built.Ground.Time, built.Dependencies.WorldKind == WorldKind.Overworld,
            built.Ground.Environment, built.Ground.Clock, built.Ground.EnvironmentBroadcast);
        this.RainOnFire = new(built.Ground.Rain, built.Ground.Players, built.Ground.Simulation, built.Character.StatusEffects);
        this.Storm = new(
            built.Dependencies.Weather, built.Ground.Rain, built.Ground.Players, built.Ground.Entropy, built.Ground.Clock, built.Dependencies.TickRate,
            new StrikeWarning(built.Dependencies.Weather, built.Ground.Rain, built.Ground.ChunkWorld, built.Ground.Simulation, built.Ground.Area, built.Ground.Outbound));
        Fishing.LineNews lineNews = new(built.Ground.Players, built.Ground.Outbound, built.Ground.Onlookers);
        built.Settlement.Replication.Entered += lineNews.ArrivedLocked;
        Fishing.FishingRolls fishingRolls = new(built.Ground.Entropy, built.Ground.Clock);
        this.FishingLines = new Fishing.FishingLines(built.Ground.Players, built.Ground.Simulation, built.Ground.Tables, built.Character.BagLocks,
            new Fishing.LineClock(built.Ground.Clock, built.Dependencies.TickRate), lineNews,
            new Fishing.BaitSupply(built.Ground.BagReplicator, built.Character.Changes));
        this.Cast = new Fishing.FishingCast(
            built.Gate, built.Ground.Players, built.Ground.Tables, this.FishingLines, new Fishing.CastTarget(built.Ground.ChunkWorld, built.Character.Combat, built.Dependencies.TileSize),
            new Fishing.BiteWait(fishingRolls, built.Ground.Rain, built.Dependencies.Weather?.RainFishingWaitMultiplier ?? 1f, built.Dependencies.TickRate));
        Fishing.FishLanding landing = new(
            new Fishing.CatchBag(built.Character.Codex, built.Creature.GroundLoot, built.Ground.RewardDelivery, built.Ground.Tables, built.Ground.BagReplicator, built.Character.Changes, built.Ground.Clock, built.Dependencies.TickRate),
            built.Character.Codex, built.Character.PlayerDeeds, built.Treasure.MapSources, built.Hand.Wear, this.FishingLines);
        Fishing.FishingStrike strike = new(
            new Fishing.BitingFish(fishingRolls, built.Ground.Tables, built.Ground.Environment, built.Ground.ChunkWorld, built.Ground.Clock, built.Dependencies.TickRate),
            fishingRolls, built.Ground.Tables, this.FishingLines, lineNews, landing, built.Ground.Clock);
        this.Reel = new Fishing.FishingReel(built.Gate, built.Ground.Players, built.Ground.Tables, this.FishingLines, strike, built.Ground.Clock, built.Dependencies.TickRate);
        this.Play = new Fishing.FishingPlay(built.Gate, built.Ground.Players, this.FishingLines, landing, built.Ground.Clock, built.Dependencies.TickRate);
        this.HomeBeds = new(built.Ground.ChunkWorld.Buildings, built.Ground.ChunkWorld.Records, built.Ground.BuildRights.Table);
        this.Meals = new(built.Ground.Simulation, built.Character.Needs);
        this.RestNews = new(built.Ground.Players, built.Ground.Onlookers, built.Ground.Outbound);
        built.Settlement.Replication.Entered += this.RestNews.ArrivedLocked;
        this.Rest = new(
            built.Ground.Simulation,
            new Needs.RestingPlaces(built.Ground.ChunkWorld, built.Character.Needs, built.Ground.Players, built.Dependencies.TileSize), built.Character.StatusEffects, built.Hand.Vehicles,
            new Needs.HomeClaim(this.HomeBeds, built.Character.Changes, built.Character.Chat, built.Dependencies.WorldId),
            built.Character.PlayerDeeds, built.Ground.Traits.GeneratorKind);
        this.Springs = new(
            built.Ground.Players, built.Ground.Simulation, built.Ground.ChunkWorld, built.Hand.Vehicles, built.Ground.Outbound,
            new Springs.SoakClock(built.Ground.Clock, built.Dependencies.TickRate),
            new Springs.SpringEase(built.Character.Needs, built.Character.StatusEffects));
        this.Interruption = new(this.Meals, this.FishingLines, this.Rest, this.Springs);
        this.Spoilage = new(built.Ground.Players, built.Character.Needs, built.Ground.BagReplicator, built.Character.Changes);

        this.FallenBody = new Death.FallenBody(built.Ground.Simulation, built.Creature.Aggro, built.Character.StatusEffects);
        this.Revival = new Death.PlayerRevival(
            built.Ground.Simulation, built.Ground.ChunkWorld, built.Dependencies.WorldKind, this.Meals, this.Rest, built.Character.Needs,
            built.Character.Changes);
    }

    internal FishingCast Cast { get; }

    internal FishingLines FishingLines { get; }

    internal FastTravel.HomeBedRule HomeBeds { get; }

    internal BlowInterruption Interruption { get; }

    internal LuckyWheelQueue LuckyWheel { get; }

    internal PlayerMeals Meals { get; }

    internal FishingReel Reel { get; }

    internal FishingPlay Play { get; }

    internal PlayerRest Rest { get; }

    internal RestNews RestNews { get; }

    internal Death.PlayerRevival Revival { get; }

    internal Death.FallenBody FallenBody { get; }

    internal BagSpoilage Spoilage { get; }

    internal Springs.SpringSoaking Springs { get; }

    internal RainOnFire RainOnFire { get; }

    internal Storm Storm { get; }

    internal WeatherSchedule WeatherSchedule { get; }

    internal WorldBossEnd BossEnd { get; }

    internal BossHorn BossHorn { get; }

    internal WorldBossCall? WorldBossCall { get; }

    internal WorldBossFight BossFight { get; }

    internal WorldBossGround BossGround { get; }

    internal WorldBossAnnouncements WorldBossAnnouncements { get; }

    internal WorldBossClaimService WorldBossClaims { get; }

    internal WorldBossSpotSearch? WorldBossSearch { get; }

    internal WorldBossService? WorldBoss { get; }

    internal WorldBossStatusSender WorldBossStatus { get; }
}
