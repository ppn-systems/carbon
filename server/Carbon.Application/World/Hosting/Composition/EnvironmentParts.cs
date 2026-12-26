// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Fishing;
using Carbon.Application.World.LuckyWheel;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Weather;
using Carbon.Application.World.WorldBoss;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes weather, world bosses, fishing and survival of one world.</summary>
internal sealed class EnvironmentParts
{
    public EnvironmentParts(WorldBlueprint built)
    {

        // ADR-111: the features that are classes of their own.
        this.LuckyWheel = new LuckyWheel.LuckyWheelQueue(new LuckyWheel.LuckyWheelSpin(
            built.Ground.Players, built.Ground.Simulation, built.Character.BagLocks, built.Ground.Tables,
            new LuckyWheel.FortuneTellerReach(built.Ground.Simulation, built.Ground.ActorsByNetworkId, built.Ground.Npcs),
            new LuckyWheel.LuckyWheelDraws(built.Ground.Entropy, built.Ground.Clock),
            new LuckyWheel.LuckyWheelAward(built.Ground.BagReplicator, built.Ground.RewardDelivery, built.Character.Changes)));
        this.WorldBoss = new WorldBoss.WorldBossService(
            built.Gate, built.Ground.Players, built.Ground.Simulation, built.Ground.ChunkWorld, built.Ground.ActorsByNetworkId, built.Creature.Creatures, built.Creature.CreatureCatalog, built.Character.StatusEffects,
            built.Character.ProgressionService, built.Dependencies.StructureCatalog, built.Ground.Tables, built.Ground.Entropy, built.Creature.GroundLoot, built.Ground.Outbound, built.Ground.RewardDelivery, built.Ground.Time, built.Ground.Logger,
            built.Dependencies.WorldKind, built.Ground.Traits.IsArena, built.Ground.Traits.IsWar, built.Dependencies.TileSize, built.Dependencies.TickRate, WorldLayers.Monster, WorldLayers.Player, built.Ground.Clock, built.Character.Changes, built.Character.BagLocks,
            built.Character.PlayerDeeds, built.Character.Power, built.Ground.Notices, built.Character.Chat, built.Ground.Area, new WorldBoss.BossKindCredit(built.Character.Codex, built.Settlement.WorldBounties), built.Ground.Shared.BossClaims, built.Ground.Shared.EveryWorld);
        this.Weather = new Weather.WeatherService(
            built.Hand.WeatherRules, built.Ground.Players, built.Ground.Simulation, built.Ground.ChunkWorld, built.Ground.Environment, built.Character.StatusEffects, built.Character.Combat, built.Ground.ActorsByNetworkId, built.Ground.Entropy,
            built.Ground.Outbound, built.Ground.Time, built.Dependencies.WorldKind, built.Dependencies.TileSize, built.Dependencies.TickRate, WorldLayers.Player | WorldLayers.Monster, built.Ground.Clock, built.Ground.Area, this.WorldBoss, built.Treasure.TreasureGuards);
        built.Hand.LateWeather.Set(this.Weather);
        Fishing.LineNews lineNews = new(built.Ground.Players, built.Ground.Outbound, built.Ground.Onlookers);
        built.Settlement.Replication.Entered += lineNews.ArrivedLocked;
        Fishing.FishingRolls fishingRolls = new(built.Ground.Entropy, built.Ground.Clock);
        this.FishingLines = new Fishing.FishingLines(built.Ground.Players, built.Ground.Simulation, built.Ground.Tables, built.Character.BagLocks, built.Ground.Clock, lineNews, built.Dependencies.TickRate);
        this.Cast = new Fishing.FishingCast(
            built.Gate, built.Ground.Players, built.Ground.Tables, this.FishingLines, new Fishing.CastTarget(built.Ground.ChunkWorld, built.Character.Combat, built.Dependencies.TileSize),
            new Fishing.BiteWait(fishingRolls, built.Ground.ChunkWorld, this.Weather, built.Hand.WeatherRules?.RainFishingWaitMultiplier ?? 1f, built.Dependencies.TileSize, built.Dependencies.TickRate));
        Fishing.FishLanding landing = new(
            new Fishing.BitingFish(fishingRolls, built.Ground.Tables, built.Ground.Environment, built.Ground.ChunkWorld, built.Ground.Clock, built.Dependencies.TickRate),
            new Fishing.CatchBag(built.Character.Codex, built.Creature.GroundLoot, built.Ground.RewardDelivery, built.Ground.Tables, built.Ground.BagReplicator, built.Character.Changes, built.Ground.Clock, built.Dependencies.TickRate),
            built.Character.PlayerDeeds, built.Treasure.MapSources, built.Hand.Wear, this.FishingLines);
        this.Reel = new Fishing.FishingReel(built.Gate, built.Ground.Players, built.Ground.Tables, this.FishingLines, landing, built.Ground.Clock, built.Dependencies.TickRate);
        this.HomeBeds = new(built.Ground.ChunkWorld.Buildings, built.Ground.ChunkWorld.Construction, built.Ground.BuildRights.Table);
        this.Survival = new Needs.SurvivalService(
            built.Gate, built.Ground.Players, built.Ground.Simulation, built.Ground.ChunkWorld, built.Character.Needs, built.Ground.Tables, built.Character.StatusEffects, built.Ground.BagReplicator, built.Character.Codex, built.Hand.Consumables,
            new Needs.RoomComfort(built.Ground.Simulation, built.Ground.ChunkWorld, built.Dependencies.StructureCatalog, built.Character.Needs, built.Dependencies.TileSize), built.Dependencies.TileSize, built.Dependencies.TickRate,
            built.Ground.Traits.IsArena, built.Ground.Clock, built.Character.Changes, built.Character.PlayerDeeds, built.Character.Combat, this.FishingLines, built.Hand.Vehicles,
            new Needs.HomeClaim(this.HomeBeds, built.Character.Changes, built.Character.Chat, built.Dependencies.WorldId));

        this.Revival = new Death.PlayerRevival(built.Ground.Simulation, built.Ground.ChunkWorld, built.Dependencies.WorldKind, this.Survival, built.Character.Changes);
    }

    internal FishingCast Cast { get; }

    internal FishingLines FishingLines { get; }

    internal FastTravel.HomeBedRule HomeBeds { get; }

    internal LuckyWheelQueue LuckyWheel { get; }

    internal FishingReel Reel { get; }

    internal Death.PlayerRevival Revival { get; }

    internal SurvivalService Survival { get; }

    internal WeatherService Weather { get; }

    internal WorldBossService WorldBoss { get; }
}
