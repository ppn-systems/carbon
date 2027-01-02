// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.World.Lifecycle;
using Carbon.Abstractions.World.Sinks;
using Carbon.Application.Data.Stores.World;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Persistence;
using Carbon.Application.World.Core.Spatial;
using Carbon.Application.World.Core.Time;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Pairs;
using Carbon.Application.World.Parties;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Persistence.Characters;
using Carbon.Application.World.Persistence.WorldState;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Entry;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Chunks;
using Carbon.Application.World.Replication.Visibility;
using Carbon.Contracts.Common.Worlds;
using Carbon.Items.Catalog;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Progression.Actors;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes the terrain, the simulation and what stands on the ground of one world.</summary>
internal sealed class GroundParts
{
    public GroundParts(WorldBlueprint built)
    {
        this.Commands = new();
        this.CodexMetadata = new();
        this.Invitations = new();
        this.Players = new();
        this.ActorsByNetworkId = new();
        this.DebugArrival = new();
        this.Outbound = new();
        this.Visibility = new SpatialAoiTracker(built.Dependencies.TileSize * 24f);
        this.Onlookers = new Onlookers(this.Visibility, this.Outbound);
        this.BagReplicator = new(this.Outbound);
        this.Environment = new();
        this.CombatHitScratch = new Entity[32];
        this.LifecycleEvents = new();
        this.Ids = new(1000UL);
        this.Clock = new();
        this.Ticks = new(this.Clock, built.Dependencies.TickRate);

        this.Logger = built.Dependencies.Logger;
        this.Npcs = built.Dependencies.Npcs;
        this.ShutdownDoors = built.Dependencies.Doors;
        this.Traits = new WorldTraits(built.Dependencies.WorldKind, built.Dependencies.GeneratorKind);
        this.Entropy = built.Dependencies.Entropy;

        this.ChunkDeltaStore = built.Dependencies.ChunkDeltaStore;
        this.BuildPermissionStore = built.Dependencies.BuildPermissions;
        this.Sinks = built.Dependencies.Sinks;
        this.Time = built.Dependencies.Time;
        this.Tables = new WorldTables(
            built.Dependencies.Economy?.ItemRules ?? ItemRules.LoadShippedDefaults(), built.Dependencies.Economy, built.Dependencies.Skills,
            built.Dependencies.Races, built.Dependencies.PropHarvest, built.Dependencies.PropRegrowth);

        this.Shared = built.Dependencies.Shared;
        this.PartyShare = new PartyShare(this.Shared.Parties);
        this.Notices = new Core.Text.NoticeBoard(this.Shared.Notices);
        this.Generator = WorldTerrain.Generator(built.Dependencies, this.Traits.IsUnderground ? this.Shared.CaveEntrances.Find(built.Dependencies.WorldSeed, built.Dependencies.Frequency, built.Dependencies.TileSize) : null);
        this.ChunkWorld = WorldTerrain.Ground(this.Generator, built.Dependencies);
        this.ChunkWorld.Water.Rules = built.Dependencies.Water;
        this.Rain = new(built.Dependencies.Weather, this.Environment, this.ChunkWorld, built.Dependencies.WorldKind == WorldKind.Overworld);
        this.EnvironmentBroadcast = new(this.Players, this.Outbound);
        this.FarmBook = new();
        this.BuildRights = this.Shared.BuildRights;
        this.CharacterWrites = this.Shared.CharacterWrites;
        this.DirtyChunks = new();
        this.ChunkRows = new(this.ChunkWorld, this.ChunkDeltaStore, this.DirtyChunks, built.Dependencies.WorldId);
        this.CharacterRows = new(built.Dependencies.CharacterStore, this.CharacterWrites);
        this.Flusher = new WorldPersistenceFlusher(
            this.ChunkRows, this.CharacterRows,
            new Persistence.WorldRowsSaver(
                built.Dependencies.WorldRows, this.CharacterWrites, built.Dependencies.WorldId, this.Shared.Bounties?.Progress.Paid,
                this.Players),
            built.Dependencies.WorldId, built.Dependencies.BuildPermissions, this.FarmBook, this.BuildRights);

        this.Simulation = new WorldSimulation(built.Dependencies.TickRate, built.Dependencies.TileSize)
        {
            WorldPhysics = this.ChunkWorld.Physics,
        };
        this.LivingPlayers = new(this.Players, this.Simulation);
        this.ChunkReach = new ChunkReach(this.Players, this.Simulation, built.Dependencies.TileSize);
        this.RewardDelivery = new(this.BagReplicator, this.Tables, this.Clock);
        this.Area = new AreaOfInterest(this.Players, this.Simulation, this.Outbound, built.Dependencies.TileSize * 24f, built.Dependencies.TileSize);
        this.NpcReach = new Actors.NpcReach(this.Simulation, this.ActorsByNetworkId, this.Npcs, WorldLayers.Npc, this.ChunkWorld.Hand);
        this.Occupancy = new Construction.TileOccupancy(this.Players, this.Simulation, this.ActorsByNetworkId, built.Dependencies.TileSize);
        this.Cooldowns = new Core.Time.AbilityCooldowns(this.Simulation, this.Clock);
        this.CooldownLedger = this.Shared.Cooldowns;
    }

    internal Dictionary<ulong, NpcActorProfile> ActorsByNetworkId { get; }

    internal AreaOfInterest Area { get; }

    internal BuildPermissionStore? BuildPermissionStore { get; }

    internal Construction.Permissions.BuildRights BuildRights { get; }

    internal CharacterRows CharacterRows { get; }

    internal CharacterWriteLedger CharacterWrites { get; }

    internal ChunkRows ChunkRows { get; }

    internal Carbon.Application.Data.Stores.World.ChunkDeltaStore ChunkDeltaStore { get; }

    internal ChunkReach ChunkReach { get; }

    internal ChunkWorld2D ChunkWorld { get; }

    internal WorldTickClock Clock { get; }

    internal WorldTicks Ticks { get; }

    internal CodexCatalogMetadata CodexMetadata { get; }

    internal Entity[] CombatHitScratch { get; }

    internal WorldCommandQueue Commands { get; }

    internal Core.Time.CooldownLedger CooldownLedger { get; }

    internal Core.Time.AbilityCooldowns Cooldowns { get; }

    internal DebugArrival DebugArrival { get; }

    internal GameplayEntropy Entropy { get; }

    internal WorldEnvironmentState Environment { get; }

    internal Farming.FarmPlotBook FarmBook { get; }

    internal WorldPersistenceFlusher Flusher { get; }

    internal Core.Persistence.DirtyChunks DirtyChunks { get; }

    internal IWorldGenerator Generator { get; }

    internal NetworkIds Ids { get; }

    internal ChatInvitations Invitations { get; }

    internal WorldLifecycleEventBuffer LifecycleEvents { get; }

    internal ILogger Logger { get; }

    internal Core.Text.NoticeBoard Notices { get; }

    internal Actors.NpcReach NpcReach { get; }

    internal NpcCatalog Npcs { get; }

    internal Construction.TileOccupancy Occupancy { get; }

    internal Onlookers Onlookers { get; }

    internal OutboundTickBuffer Outbound { get; }

    internal BagReplicator BagReplicator { get; }

    internal Players.LivingPlayers LivingPlayers { get; }

    internal Players.Economy.RewardDelivery RewardDelivery { get; }

    internal WorldSinks Sinks { get; }

    internal PartyShare PartyShare { get; }

    internal Weather.EnvironmentBroadcast EnvironmentBroadcast { get; }

    internal Weather.Rain Rain { get; }

    internal PlayerRegistry Players { get; }

    internal Hosting.SharedWorldState Shared { get; }

    internal ShutdownDoors ShutdownDoors { get; }

    internal WorldSimulation Simulation { get; }

    internal WorldTables Tables { get; }

    internal TimeProvider Time { get; }

    internal WorldTraits Traits { get; }

    internal SpatialAoiTracker Visibility { get; }
}
