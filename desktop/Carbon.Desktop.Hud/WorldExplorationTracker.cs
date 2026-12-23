// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Desktop.Rendering.World;
using Carbon.Desktop.VectorArt;
using Carbon.Maps.Generators;

namespace Carbon.Desktop.Hud;

/// <summary>
/// Tracks world exploration history (<see cref="ExploredMapArchive"/>), arrival notifications,
/// and airship world-transition cutscene timers.
/// </summary>
internal sealed class WorldExplorationTracker
{
    private string? _lastObservedWorldId;
    private WorldKind _lastObservedWorldKind;

    public ExploredMapArchive Archive { get; } = new();

    public float AirshipFlightRemaining { get; private set; }

    public bool AirshipFlightAscending { get; private set; }

    public void UpdateExploration(
        IWorldReadModel world,
        IVectorArtLibrary? art,
        ToastFeedWidget toasts,
        float frameDt,
        int maxChunksToBake = 4)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(toasts);
        if (!world.IsReady)
        {
            return;
        }

        this.Archive.BindWorld(world.WorldSeed, world.ActiveCharacterName, world.WorldId);
        this.Archive.RecordAroundPlayer(world.ChunkWorld, art, world.LocalPlayerInterpolatedPosition, frameDt, maxChunksToBake: maxChunksToBake);
        if (world.LocalDeath is not null)
        {
            this.Archive.RecordDeathMarker(world.LocalPlayerInterpolatedPosition, world.ChunkWorld.TileSize);
        }

        if (this.Archive.CheckArrival(world.LocalPlayerInterpolatedPosition, world.ChunkWorld.TileSize, 5f, out string arrivedLabel))
        {
            toasts.Push(GameText.Format("world_map.arrived_toast", new TextArg("name", arrivedLabel)));
        }
    }

    public void TrackWorldTransition(IWorldReadModel world)
    {
        this.Archive.BindWorld(world.WorldSeed, world.ActiveCharacterName, world.WorldId);
        if (_lastObservedWorldId is not null &&
            !string.Equals(_lastObservedWorldId, world.WorldId, StringComparison.Ordinal) &&
            (_lastObservedWorldKind == WorldKind.TownHub || world.WorldKind == WorldKind.TownHub) &&
            !IsArena(_lastObservedWorldId) && !IsArena(world.WorldId))
        {
            this.AirshipFlightRemaining = AirshipFlightCutscene.DurationSeconds;
            this.AirshipFlightAscending = world.WorldKind == WorldKind.TownHub;
        }

        _lastObservedWorldId = world.WorldId;
        _lastObservedWorldKind = world.WorldKind;
    }

    // The Tower and Rift Keepers send players in and out (ADR-095, ADR-106); no airship flies there.
    private static bool IsArena(string worldId) =>
        string.Equals(worldId, WorldGeneratorFactory.TowerKind, StringComparison.Ordinal) ||
        string.Equals(worldId, WorldGeneratorFactory.RiftKind, StringComparison.Ordinal);

    public void StepCutscene(float frameDt) =>
        this.AirshipFlightRemaining = Math.Max(0f, this.AirshipFlightRemaining - frameDt);
}
