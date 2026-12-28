// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Farming;
using Carbon.Application.World.FastTravel;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Generators;
using Carbon.Maps.Worlds;
using System;
using System.Threading.Tasks;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes farming, travel, auction, mail and the guild vault of one world.</summary>
internal sealed class FieldParts
{
    public FieldParts(WorldBlueprint built)
    {
        // Farming (ADR-103): a world without fields has no parts of it, and still answers a build.
        Farming.OwnerNotices ownerNotices = new(built.Ground.Players, built.Character.Chat);
        Farming.NoFarmland noFarmland = new(ownerNotices);
        if (built.Dependencies.WorldKind == WorldKind.Overworld && built.Dependencies.Farming is { } farmRules && built.Dependencies.FarmingOdds is { } farmOdds)
        {
            Farming.FieldClimate climate = new(farmRules, built.Dependencies.Weather, built.Ground.Entropy, built.Ground.Time);
            Farming.SprinklerCoverage sprinklers = new(built.Ground.ChunkWorld, built.Ground.BuildRights.Table, built.Settlement.Defence, farmRules);
            Farming.PlotNews plotNews = new(climate, built.Ground.Outbound, built.Ground.Area.AppendTileRecipients);
            this.FieldNight = new(built.Ground.FarmBook, climate, plotNews);
            Farming.PlotFootings footings = new(built.Ground.ChunkWorld, built.Ground.FarmBook, sprinklers, built.Settlement.Defence, climate, plotNews);
            Farming.PlotShelter shelter = new(built.Ground.ChunkWorld, built.Ground.FarmBook, sprinklers, climate, plotNews);
            Farming.BuiltPlots builtPlots = new(built.Ground.FarmBook, sprinklers, footings, shelter);
            Farming.HandBag handBag = new(built.Ground.BagReplicator, built.Character.Changes);
            Farming.HarvestSavePace? pace = built.Dependencies.FarmPlots is null ? null : new(built.Character.LateSaves, built.Ground.Clock, built.Dependencies.TickRate);
            Farming.PlotReaping reaping = new(
                climate, new Farming.HarvestRoll(farmOdds, built.Ground.Entropy, built.Ground.Clock), built.Ground.Tables, built.Ground.RewardDelivery, built.Character.Codex, built.Character.PlayerDeeds, built.Ground.ChunkWorld.Records);
            Farming.PlotWork work = new(
                built.Ground.BuildRights.Table, new Farming.PlotTending(climate), reaping, new Farming.WorkedPlot(built.Ground.FarmBook, plotNews, handBag, built.Character.Exchanges, pace));
            Farming.FarmHand hand = new(
                built.Gate,
                new Farming.HandReach(built.Ground.LivingPlayers, built.Character.BagLocks, built.Hand.Vehicles, built.Dependencies.StructureCatalog, built.Dependencies.TileSize, built.Ground.ChunkWorld.Hand),
                new Farming.HeldItems(built.Ground.Tables),
                new Farming.FieldPlots(built.Ground.ChunkWorld, builtPlots, built.Ground.FarmBook),
                work,
                new Farming.WateringCanFill(farmRules, built.Ground.ChunkWorld, built.Ground.Tables, handBag));
            this.Fields = new Farming.FarmFields(
                hand,
                builtPlots,
                shelter,
                new(built.Gate, built.Ground.Players, built.Ground.Simulation, built.Ground.FarmBook, climate, plotNews, built.Dependencies.TileSize),
                new(built.Dependencies.FarmPlots, built.Ground.ChunkWorld, built.Ground.FarmBook, sprinklers, footings, builtPlots, climate),
                pace,
                new(built.Ground.ChunkWorld, footings, built.Ground.FarmBook, climate));
            this.PlotGate = new Farming.PlotPermission(
                farmRules, built.Ground.ChunkWorld, built.Ground.FarmBook, sprinklers, ownerNotices, noFarmland).Check;
        }
        else
        {
            this.PlotGate = (ownerId, _, _, _) => noFarmland.Refuse(ownerId);
        }

        this.Handovers = new HandoverParts(
            built, this.Fields?.Pace is { } harvests ? harvests.SaveBeforeHoldAsync : static _ => Task.CompletedTask);
        this.TravelWeariness = new FastTravel.TravelWeariness(built.Gate, built.Ground.Players, built.Character.StatusEffects, built.Dependencies.TickRate);
        this.Travel = new FastTravel.TravelRules(built.Character.SaveHolds, built.Ground.Clock, built.Dependencies.TickRate, built.Ground.Traits.IsWar, this.TravelWeariness);
        this.StationAccess = new FastTravel.StationAccess(built.Gate, built.Ground.Players, built.Ground.Simulation, built.Ground.ChunkWorld);
        this.WaystoneNames = new FastTravel.WaystoneNames(
            built.Gate, built.Ground.Players, built.Ground.ChunkWorld, this.StationAccess, built.Dependencies.NameMask, built.Ground.Flusher.MarkTileDirty);
        this.TravelPlaces = new FastTravel.TravelPlaces(
            built.Gate, built.Dependencies.WorldId, built.Ground.Players, built.Ground.ChunkWorld, built.Environment.HomeBeds, this.WaystoneNames,
            built.Dependencies.Frequency);
        this.Stillness = new Acts.StillnessCheck(built.Ground.Simulation, built.Hand.Mounts.IsRidingLocked, built.Dependencies.Journeys.BreakDistance);
        FastTravel.JourneyNews news = new(built.Ground.Outbound);
        FastTravel.JourneyTimer timer = new(built.Ground.Clock, built.Dependencies.TickRate, built.Dependencies.Journeys);
        this.JourneyDepartures = new FastTravel.JourneyDepartures(
            built.Gate,
            new FastTravel.ScrollFare(built.Ground.Tables, built.Ground.BagReplicator, built.Character.Changes),
            departure => this.Handovers.Delivery.Deliver(departure.CharacterId, departure.Scroll!.Value, bagSlot: -1, gold: 0L, default),
            news,
            built.Ground.Logger);
        this.Journeys = new FastTravel.JourneyPreparations(
            built.Gate, built.Ground.Players, this.Travel, this.Stillness, timer, news, new Acts.PreparingMarks(built.Ground.Simulation));
        this.JourneyWatch = new FastTravel.JourneyWatch(
            built.Ground.Players, this.Journeys, this.Stillness, this.Travel, this.StationAccess, this.JourneyDepartures, timer);
        this.BalloonArrivals = new FastTravel.BalloonArrivals(
            built.Gate,
            built.Ground.ChunkWorld,
            string.Equals(built.Dependencies.GeneratorKind, WorldGeneratorFactory.SkyhavenKind, StringComparison.OrdinalIgnoreCase)
                ? HandCraftedMapCatalog.Skyhaven.BalloonDockTile
                : null);
    }

    internal Farming.FieldNight? FieldNight { get; }

    internal JourneyDepartures JourneyDepartures { get; }

    internal JourneyPreparations Journeys { get; }

    internal JourneyWatch JourneyWatch { get; }

    internal TravelWeariness TravelWeariness { get; }

    internal BalloonArrivals BalloonArrivals { get; }

    internal Acts.StillnessCheck Stillness { get; }

    internal StationAccess StationAccess { get; }

    internal TravelPlaces TravelPlaces { get; }

    internal WaystoneNames WaystoneNames { get; }

    internal FarmFields? Fields { get; }

    /// <summary>Gets who says whether a new plot or sprinkler may be built (ADR-103 D1).</summary>
    internal Func<ulong, StructureKind, int, int, BuildOutcomeCode> PlotGate { get; }

    internal HandoverParts Handovers { get; }

    internal TravelRules Travel { get; }
}
