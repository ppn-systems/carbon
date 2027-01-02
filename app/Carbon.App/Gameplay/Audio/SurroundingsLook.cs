// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Connection;
using Carbon.App.Abstractions.World.Activities;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Audio.Environment;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.App.Rendering.World;
using Carbon.App.Rendering.World.Fishing;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building;

namespace Carbon.App.Gameplay.Audio;

/// <summary>Reads what sounds about the hero: the world they stand in, their line in the water and the sky.</summary>
internal sealed class SurroundingsLook(IWorldTerrainView terrain, IConnectionStatus connection, ISeasonSession season)
{
    private readonly FireworkView[] _sky = new FireworkView[FireworkLights.Shots];
    private readonly ChargeView[] _charges = new ChargeView[48];
    private readonly DoorSounds _doors = new();

    /// <summary>The world about the tile the hero stands on.</summary>
    public Surroundings Around(
        BuildingGrid buildings, (int X, int Y) tile, bool night, float rain, BiomeKind ground, (uint Count, Vector2 Where) lightning)
    {
        float tileSize = terrain.ChunkWorld.TileSize;
        return new Surroundings(
            terrain.WorldId,
            terrain.WorldKind,
            night,
            new Rainfall(rain, RainPlaceAt(buildings, tile.X, tile.Y, ground)),
            tileSize,
            this.FiresAround(buildings, tile, tileSize, ground),
            _doors.Look(buildings, tile.X, tile.Y, tileSize, terrain.WorldId),
            lightning.Count,
            lightning.Where,
            connection.LinkState != SessionLinkState.Online);
    }

    /// <summary>The line in the water. The cast's own story says when its float lands and its fish breaks out.</summary>
    public WaterLine Line(FishingView line, float tileSize, bool still) => new(
        line,
        new Vector2((line.TileX + 0.5f) * tileSize, (line.TileY + 0.5f) * tileSize),
        CastStory.LandsAfter(still),
        CastStory.BreaksAfter(still),
        terrain.Fishing.Fight is { IsRunning: true, IsCovering: false });

    /// <summary>Takes this frame's fireworks and returns how many there are.</summary>
    public int CopySky() => season.CopyFireworks(_sky);

    /// <summary>The fireworks of the last copy.</summary>
    public ReadOnlyMemory<FireworkView> Sky(int shots) => _sky.AsMemory(0, shots);

    /// <summary>Takes this frame's charges.</summary>
    public ReadOnlyMemory<ChargeView> Charges() => _charges.AsMemory(0, terrain.Hazards.Charges.Copy(_charges));

    // Lava lies only in the underworld, so nowhere else is it looked for.
    private NearbyFires FiresAround(BuildingGrid buildings, (int X, int Y) tile, float tileSize, BiomeKind ground)
    {
        NearbyFires fires = FireSearch.Around(buildings, tile.X, tile.Y, tileSize);
        return BiomeLand.IsUnderworld(ground) ? fires with { Lava = LavaSearch.Nearest(terrain.ChunkWorld, tile.X, tile.Y) } : fires;
    }

    // A land of snow shows snow and no rain, roof or not.
    private static RainPlace RainPlaceAt(BuildingGrid buildings, int tileX, int tileY, BiomeKind ground) =>
        SnowLand.Is(ground) ? RainPlace.SnowLand
        : buildings.Roofs.IsRoofedAt(tileX, tileY) ? RainPlace.Roof
        : RainPlace.OpenSky;
}
