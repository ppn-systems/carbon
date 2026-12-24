// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.S2C;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Desktop.Networking.World;
using Carbon.Desktop.Abstractions.Configuration.Synced;

namespace Carbon.Desktop.Networking.Session;

/// <summary>
/// Client-side construction view: tracks sites and deconstructions pushed by the server and previews placements with
/// the same <see cref="ConstructionEngine"/> rules the server uses, from the server's synced <c>structures.json</c>
/// (<see cref="SyncedStructureCatalog"/>). Nothing here mutates authoritative state.
/// </summary>
public sealed partial class MultiplayerSession
{

    /// <inheritdoc/>
    public float BuildReachTiles => _gameData.Structures.Current?.Rules.PlacementReachTiles ?? 0f;

    /// <inheritdoc/>
    public StructureCatalog? StructureDefinitions => _gameData.Structures.Current;

    private readonly ConstructionSession _construction = new();

    // ADR-045 D7: a generator caches its own world's river regions, so the session keeps one per seed and catalog. The
    // menu backdrop and the world it enters share it, and so do re-entries into the same world: none rebuilds regions
    // the other already built.
    private readonly Lock _generatorGate = new();
    private ProceduralWorldGenerator? _generator;
    private ulong _generatorSeed;
    private StructureCatalog? _generatorStructures;

    /// <summary>
    /// Gets the local world generator for <paramref name="seed"/>, creating it the first time. Villages are planned from
    /// <c>structures.json</c> footprints, so the generator takes the server's synced catalog; entering the world waits for
    /// the config sync. The same seed and catalog return the same generator (the backdrop's, for the world it shows).
    /// </summary>
    /// <exception cref="InvalidOperationException">Thrown before the first config sync.</exception>
    internal ProceduralWorldGenerator CreateWorldGenerator(ulong seed)
    {
        StructureCatalog structures = _gameData.Structures.Current ?? throw new InvalidOperationException("structures.json has not been synced from the server yet.");
        lock (_generatorGate)
        {
            if (_generator is null || _generatorSeed != seed || !ReferenceEquals(_generatorStructures, structures))
            {
                _generator = new(seed, structures: structures);
                _generatorSeed = seed;
                _generatorStructures = structures;
            }

            return _generator;
        }
    }

    /// <inheritdoc/>
    public ProceduralWorldGenerator? TryCreateWorldGenerator(ulong seed) =>
        _gameData.Structures.Current is null ? null : this.CreateWorldGenerator(seed);

    internal Carbon.Maps.Generators.IWorldGenerator CreateZoneGenerator(string generatorKind, ulong seed, float frequency, float tileSize)
    {
        StructureCatalog structures = _gameData.Structures.Current ?? throw new InvalidOperationException("structures.json has not been synced from the server yet.");
        bool isProcedural =
            !string.Equals(generatorKind, Carbon.Maps.Generators.WorldGeneratorFactory.SkyhavenKind, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(generatorKind, Carbon.Maps.Generators.WorldGeneratorFactory.CavernKind, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(generatorKind, Carbon.Maps.Generators.WorldGeneratorFactory.TowerKind, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(generatorKind, Carbon.Maps.Generators.WorldGeneratorFactory.RiftKind, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(generatorKind, Carbon.Maps.Generators.WorldGeneratorFactory.WarfieldKind, StringComparison.OrdinalIgnoreCase);

        if (isProcedural &&
            MathF.Abs(frequency - Carbon.Maps.Generators.ProceduralWorldGenerator.DefaultFrequency) < 1e-7f &&
            MathF.Abs(tileSize - Carbon.Maps.Generators.WorldGenerationConfig.DefaultTileSize) < 1e-4f)
        {
            return this.CreateWorldGenerator(seed);
        }

        return Carbon.Maps.Generators.WorldGeneratorFactory.Create(generatorKind, seed, frequency, tileSize, structures);
    }

    internal void InitializeZoneWorldLocked(
        string worldId,
        WorldKind worldKind,
        string generatorKind,
        ulong worldSeed,
        float frequency,
        Vector2 initialPos)
    {
        _world.Id = string.IsNullOrWhiteSpace(worldId) ? "skyhaven" : worldId;
        _world.Kind = worldKind;
        _world.GeneratorKind = string.IsNullOrWhiteSpace(generatorKind) ? "skyhaven" : generatorKind;
        _world.Seed = worldSeed;

        Carbon.Maps.Generators.IWorldGenerator generator = this.CreateZoneGenerator(_world.GeneratorKind, worldSeed, frequency, _avatar.TileSize);
        _world.ChunkWorld = new ChunkWorld2D(generator, _avatar.TileSize, frequency) { WaterRules = _waterRules.Current };
        if (string.Equals(_world.GeneratorKind, "skyhaven", StringComparison.OrdinalIgnoreCase))
        {
            Carbon.Maps.Worlds.SkyhavenLayout.MaterializeSkyhaven(_world.ChunkWorld, generator.Structures);
        }
        else if (worldKind == WorldKind.Overworld)
        {
            Carbon.Maps.Worlds.SkyhavenLayout.MaterializeOverworldSpawnBalloon(_world.ChunkWorld, generator.Structures, _world.ChunkWorld.SpawnTile);
        }

        _construction.ClearLocked();
        _cavePortals = new Carbon.Maps.Caverns.CavePortalStreamer(_world.ChunkWorld);
        this.StreamAndMaterializeAroundLocked(_world.ChunkWorld, initialPos, chunkRadius: 4, evictionRadius: 8);
        _world.Simulation = new WorldSimulation(_clock.TickRate, _avatar.TileSize)
        {
            WorldPhysics = _world.ChunkWorld,
        };
        _avatar.Entity = _world.Simulation.SpawnNetworkEntity(_avatar.NetworkId, initialPos, radius: 7f);
        this.SyncLocalPlayerCreativePhysicsLocked();
        _world.Simulation.Entities.SetVelocity(_avatar.Entity, new Velocity2D(0f, 0f, 5f));
        _avatar.RefreshReadyLocked();
    }

    internal void StreamAndMaterializeAroundLocked(ChunkWorld2D chunkWorld, Vector2 centerWorldPos, int chunkRadius, int evictionRadius)
    {
        chunkWorld.UpdateAroundPosition(centerWorldPos, chunkRadius, evictionRadius);

        int centerChunkX = Chunk2D.ToChunkCoord((int)MathF.Floor(centerWorldPos.X / _avatar.TileSize));
        int centerChunkY = Chunk2D.ToChunkCoord((int)MathF.Floor(centerWorldPos.Y / _avatar.TileSize));
        _lastStreamedChunkWorld = chunkWorld;
        _lastStreamedChunkX = centerChunkX;
        _lastStreamedChunkY = centerChunkY;

        _touchedCaveChunksScratch.Clear();
        int placed = _cavePortals?.EnsureAroundChunkRadius(centerChunkX, centerChunkY, chunkRadius, _touchedCaveChunksScratch) ?? 0;
        if (placed <= 0)
        {
            return;
        }

        foreach (long packedKey in _touchedCaveChunksScratch)
        {
            (int dirtyCx, int dirtyCy) = Chunk2D.UnpackKey(packedKey);
            _world.DirtyChunks.Add((dirtyCx, dirtyCy));
        }
    }

    /// <inheritdoc/>
    public void CopyConstructionMarkers(List<ConstructionMarker> destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        lock (_world.Gate)
        {
            _construction.CopyMarkersLocked(destination);
        }
    }

    /// <inheritdoc/>
    public BuildOutcomeCode PreviewPlacement(int tileX, int tileY, StructureKind type, StructureRotation rotation, out int width, out int height)
    {
        width = 1;
        height = 1;
        if (_gameData.Structures.Current is not { } catalog || !catalog.TryGet(type, out StructureDefinition definition))
        {
            return BuildOutcomeCode.UnknownStructure;
        }

        (width, height) = definition.GetFootprint(rotation);

        // Snapshot entity positions before taking the world lock (both properties synchronize internally).
        IReadOnlyList<RemoteEntityView> remotes = this.RemoteEntities;
        Vector2 local = this.LocalPlayerInterpolatedPosition;

        lock (_world.Gate)
        {
            if (_world.ChunkWorld is null)
            {
                return BuildOutcomeCode.NotFound;
            }

            return _construction.PreviewLocked(_world.ChunkWorld, catalog, remotes, local, _avatar.TileSize, tileX, tileY, type, rotation);
        }
    }

    private void OnMapConstructionChanged(MapConstructionChanged pkt)
    {
        ConstructionMarker marker = new(
            pkt.TileX,
            pkt.TileY,
            Math.Max(1, pkt.Size & 0x0F),
            Math.Max(1, pkt.Size >> 4),
            (StructureKind)pkt.StructureType,
            (StructureRotation)(pkt.Rotation & 0x03),
            (ConstructionStage)pkt.Stage,
            Math.Clamp(pkt.Progress, 0f, 1f),
            pkt.IsDeconstruction);

        // The marker is a copy, so the mutation can run later on the main thread (audit TS-2).
        this.PostWorldMutation(WorldInboxEvent.ForConstructionMarker(marker));
    }

    void IWorldInboxSink.ApplyConstructionMarker(ConstructionMarker marker)
    {
        lock (_world.Gate)
        {
            _construction.ApplyMarkerLocked(in marker, _world.ChunkWorld, _gameData.Structures.Current);
        }
    }

    /// <summary>Refreshes site markers from a chunk delta just imported under the world lock.</summary>
    void IWorldInboxSink.OnChunkDeltaImportedLocked(ChunkDelta delta) => _construction.OnChunkDeltaImportedLocked(delta, _gameData.Structures.Current);
}
