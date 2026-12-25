// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Desktop.Rendering.World.Flight;
using Carbon.Desktop.VectorArt;

namespace Carbon.Desktop.Hud;

/// <summary>
/// Tracks world exploration history (<see cref="ExploredMapArchive"/>), arrival notifications,
/// and airship world-transition cutscene timers.
/// </summary>
internal sealed class WorldExplorationTracker
{
    private string? _lastObservedWorldId;
    private WorldKind _lastObservedWorldKind;
    private bool _dead;
    private DeathLootTrail? _fallen;
    private string? _fallenCharacter;

    public ExploredMapArchive Archive { get; } = new();

    /// <summary>Gets the film drawn while <see cref="AirshipFlightRemaining"/> runs.</summary>
    public AirshipFlight Flight { get; } = new();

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
        this.FollowDeath(world);

        if (this.Archive.CheckArrival(world.LocalPlayerInterpolatedPosition, world.ChunkWorld.TileSize, 5f, out string arrivedLabel))
        {
            toasts.Push(GameText.Format("world_map.arrived_toast", new TextArg("name", arrivedLabel)));
        }
    }

    /// <summary>Follows a death while the dead screen holds the frame, and nothing else of exploration.</summary>
    public void FollowDeathInWorld(IWorldReadModel world)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (world.IsReady)
        {
            this.Archive.BindWorld(world.WorldSeed, world.ActiveCharacterName, world.WorldId);
            this.FollowDeath(world);
        }
    }

    // The spot is taken at the first sight of the death: the respawn moves the player before the screen closes.
    internal void FollowDeath(IWorldReadModel world)
    {
        if (world.LocalDeath is DeathView death)
        {
            if (!_dead)
            {
                _dead = true;
                float tileSize = MathF.Max(1f, world.ChunkWorld.TileSize);
                Vector2 tile = world.LocalPlayerInterpolatedPosition / tileSize;
                this.Archive.RecordDeathMarker(world.LocalPlayerInterpolatedPosition, tileSize);
                _fallen = death.Loot is { } loot ? new DeathLootTrail(world.WorldId, tile.X, tile.Y, loot) : null;
                _fallenCharacter = world.ActiveCharacterName;
            }

            return;
        }

        if (_fallen is { } trail && string.Equals(_fallenCharacter, world.ActiveCharacterName, StringComparison.Ordinal))
        {
            this.Archive.TrackLoot(trail);
        }

        _fallen = null;
        _dead = false;
    }

    public void TrackWorldTransition(IWorldReadModel world)
    {
        this.Archive.BindWorld(world.WorldSeed, world.ActiveCharacterName, world.WorldId);
        if (_lastObservedWorldId is not null &&
            !string.Equals(_lastObservedWorldId, world.WorldId, StringComparison.Ordinal) &&
            (_lastObservedWorldKind == WorldKind.TownHub || world.WorldKind == WorldKind.TownHub) &&
            !ArenaWorlds.Contains(_lastObservedWorldId) && !ArenaWorlds.Contains(world.WorldId))
        {
            this.Flight.Release();
            this.AirshipFlightRemaining = FlightTimeline.Duration;
            this.AirshipFlightAscending = world.WorldKind == WorldKind.TownHub;
        }

        _lastObservedWorldId = world.WorldId;
        _lastObservedWorldKind = world.WorldKind;
    }

    public void StepCutscene(float frameDt)
    {
        this.AirshipFlightRemaining = Math.Max(0f, this.AirshipFlightRemaining - frameDt);
        if (this.AirshipFlightRemaining <= 0f)
        {
            this.Flight.Release();
        }
    }
}
