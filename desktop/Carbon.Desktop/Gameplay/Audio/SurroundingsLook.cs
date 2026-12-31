// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Connection;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Audio.Environment;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.World;
using Carbon.Desktop.Rendering.World.Fishing;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building;

namespace Carbon.Desktop.Gameplay.Audio;

/// <summary>Reads what sounds about the hero: the world they stand in, their line in the water and the sky.</summary>
internal sealed class SurroundingsLook
{
    private readonly FireworkView[] _sky = new FireworkView[FireworkLights.Shots];
    private readonly DoorSounds _doors = new();

    /// <summary>The world about the tile the hero stands on.</summary>
    public Surroundings Around(
        IWorldTerrainView terrain, IConnectionStatus connection, BuildingGrid buildings, (int X, int Y) tile, bool night, float rain, BiomeKind ground,
        (uint Count, Vector2 Where) lightning)
    {
        float tileSize = terrain.ChunkWorld.TileSize;
        return new Surroundings(
            terrain.WorldId,
            terrain.WorldKind,
            night,
            new Rainfall(rain, RainPlaceAt(buildings, tile.X, tile.Y, ground)),
            tileSize,
            FireSearch.Around(buildings, tile.X, tile.Y, tileSize),
            _doors.Look(buildings, tile.X, tile.Y, tileSize, terrain.WorldId),
            lightning.Count,
            lightning.Where,
            connection.LinkState != SessionLinkState.Online);
    }

    /// <summary>The line in the water. The cast's own story says when its float lands and its fish breaks out.</summary>
    public static WaterLine Line(IFishingSession fishing, FishingView line, float tileSize, bool still) => new(
        line,
        new Vector2((line.TileX + 0.5f) * tileSize, (line.TileY + 0.5f) * tileSize),
        CastStory.LandsAfter(still),
        CastStory.BreaksAfter(still),
        fishing.Fight is { IsRunning: true, IsCovering: false });

    /// <summary>Takes this frame's fireworks and returns how many there are.</summary>
    public int CopySky(ISeasonSession season) => season.CopyFireworks(_sky);

    /// <summary>The fireworks of the last copy.</summary>
    public ReadOnlyMemory<FireworkView> Sky(int shots) => _sky.AsMemory(0, shots);

    // A land of snow shows snow and no rain, roof or not.
    private static RainPlace RainPlaceAt(BuildingGrid buildings, int tileX, int tileY, BiomeKind ground) =>
        SnowLand.Is(ground) ? RainPlace.SnowLand
        : buildings.Roofs.IsRoofedAt(tileX, tileY) ? RainPlace.Roof
        : RainPlace.OpenSky;
}
