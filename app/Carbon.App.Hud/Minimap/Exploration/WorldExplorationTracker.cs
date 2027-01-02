// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Identity;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Hud.Common.Toasts;
using Carbon.App.Hud.Minimap.Pins;
using Carbon.App.VectorArt;

namespace Carbon.App.Hud.Minimap.Exploration;

/// <summary>
/// Tracks world exploration history (<see cref="ExploredMap"/>), deaths and arrival notifications.
/// </summary>
internal sealed class WorldExplorationTracker
{
    private bool _dead;
    private DeathLootTrail? _fallen;
    private string? _fallenCharacter;

    /// <summary>Initializes a new instance of the <see cref="WorldExplorationTracker"/> class.</summary>
    /// <param name="mapsDirectory">The folder of the maps; <see cref="string.Empty"/> stores nothing.</param>
    public WorldExplorationTracker(string mapsDirectory) => this.Map = new ExploredMap(mapsDirectory);

    public ExploredMap Map { get; }

    public void UpdateExploration(
        ICharacterProfile profile, IWorldTerrainView terrain, IDeathSession death,
        IVectorArtLibrary? art,
        ToastFeedWidget toasts,
        float frameDt,
        int maxChunksToBake = 4)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(terrain);
        ArgumentNullException.ThrowIfNull(death);
        ArgumentNullException.ThrowIfNull(toasts);
        if (!terrain.IsReady)
        {
            return;
        }

        this.Map.BindWorld(terrain.WorldSeed, profile.ActiveCharacterName, terrain.WorldId);
        this.Map.RecordAroundPlayer(terrain.ChunkWorld, art, terrain.LocalPlayerInterpolatedPosition, frameDt, maxChunksToBake: maxChunksToBake);
        this.Map.SightKeeper(terrain.RemoteEntities, terrain.ChunkWorld.TileSize);
        this.FollowDeath(profile, terrain, death);

        if (this.Map.Way.CheckArrival(terrain.LocalPlayerInterpolatedPosition, terrain.ChunkWorld.TileSize, 5f, out string arrivedLabel))
        {
            toasts.Push(GameText.Format("world_map.arrived_toast", new TextArg("name", arrivedLabel)));
        }
    }

    /// <summary>Follows a death while the dead screen holds the frame, and nothing else of exploration.</summary>
    public void FollowDeathInWorld(ICharacterProfile profile, IWorldTerrainView terrain, IDeathSession death)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(terrain);
        ArgumentNullException.ThrowIfNull(death);
        if (terrain.IsReady)
        {
            this.Map.BindWorld(terrain.WorldSeed, profile.ActiveCharacterName, terrain.WorldId);
            this.FollowDeath(profile, terrain, death);
        }
    }

    // The spot is taken at the first sight of the death: the respawn moves the player before the screen closes.
    internal void FollowDeath(ICharacterProfile profile, IWorldTerrainView terrain, IDeathSession deathFeature)
    {
        if (deathFeature.View is DeathView death)
        {
            if (!_dead)
            {
                _dead = true;
                float tileSize = MathF.Max(1f, terrain.ChunkWorld.TileSize);
                Vector2 tile = terrain.LocalPlayerInterpolatedPosition / tileSize;
                this.Map.Way.RecordDeath(terrain.LocalPlayerInterpolatedPosition, tileSize);
                _fallen = death.Loot is { } loot ? new DeathLootTrail(terrain.WorldId, tile.X, tile.Y, loot) : null;
                _fallenCharacter = profile.ActiveCharacterName;
            }

            return;
        }

        if (_fallen is { } trail && string.Equals(_fallenCharacter, profile.ActiveCharacterName, StringComparison.Ordinal))
        {
            this.Map.Way.TrackLoot(trail);
        }

        _fallen = null;
        _dead = false;
    }
}
