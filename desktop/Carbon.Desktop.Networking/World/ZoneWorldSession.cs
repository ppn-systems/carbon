// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Common.Worlds;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Session;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Desktop.Networking.World;

/// <summary>
/// The zone the player is in: its world built on entry from the zone's generator, with the player's figure in it.
/// </summary>
internal sealed class ZoneWorldSession
{
    private readonly ReplicatedWorld _world;
    private readonly LocalAvatar _avatar;
    private readonly ServerClock _clock;
    private readonly SwimSession _swim;
    private readonly FlightBody _body;
    private readonly ConstructionSession _construction;

    /// <summary>Initializes the session.</summary>
    public ZoneWorldSession(
        ReplicatedWorld world,
        LocalAvatar avatar,
        ServerClock clock,
        ZoneGenerators generators,
        SwimSession swim,
        FlightBody body,
        ConstructionSession construction,
        ChunkSurroundings surroundings)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        this.Generators = generators ?? throw new ArgumentNullException(nameof(generators));
        this.Surroundings = surroundings ?? throw new ArgumentNullException(nameof(surroundings));
        _construction = construction ?? throw new ArgumentNullException(nameof(construction));
        _swim = swim ?? throw new ArgumentNullException(nameof(swim));
        _body = body ?? throw new ArgumentNullException(nameof(body));
    }

    /// <summary>Gets the local generators of the zones.</summary>
    public ZoneGenerators Generators { get; }

    /// <summary>Gets what streams and asks around the player.</summary>
    public ChunkSurroundings Surroundings { get; }

    public void InitializeZoneWorldLocked(
        string worldId,
        WorldKind worldKind,
        string generatorKind,
        ulong worldSeed,
        float frequency,
        Vector2 initialPos)
    {
        _world.Id = ReplicatedWorld.Named(worldId);
        _world.Kind = worldKind;
        _world.GeneratorKind = ReplicatedWorld.Named(generatorKind);
        _world.Seed = worldSeed;

        IWorldGenerator generator = this.Generators.CreateZoneGenerator(_world.GeneratorKind, worldSeed, frequency, _avatar.TileSize);
        _world.ChunkWorld = new ChunkWorld2D(generator, _avatar.TileSize, frequency);
        _world.ChunkWorld.Water.Rules = _swim.WaterRules;
        if (string.Equals(_world.GeneratorKind, WorldGeneratorFactory.SkyhavenKind, StringComparison.OrdinalIgnoreCase))
        {
            Carbon.Maps.Worlds.SkyhavenLayout.MaterializeSkyhaven(_world.ChunkWorld, generator.Structures);
        }
        else if (worldKind == WorldKind.Overworld)
        {
            Carbon.Maps.Worlds.SkyhavenLayout.MaterializeOverworldSpawnBalloon(_world.ChunkWorld, generator.Structures, _world.ChunkWorld.SpawnTile);
        }

        _construction.ClearLocked();
        this.Surroundings.BeginLocked(_world.ChunkWorld);
        this.Surroundings.RecentreLocked(initialPos);
        _world.Simulation = new WorldSimulation(_clock.TickRate, _avatar.TileSize)
        {
            WorldPhysics = _world.ChunkWorld.Physics,
        };
        _avatar.Entity = _world.Simulation.SpawnNetworkEntity(_avatar.NetworkId, initialPos, radius: 7f);
        _body.SyncPhysicsLocked();
        _world.Simulation.Entities.SetVelocity(_avatar.Entity, new Velocity2D(0f, 0f, 5f));
        _avatar.RefreshReadyLocked();
    }
}
