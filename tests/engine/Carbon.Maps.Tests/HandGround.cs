// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;
using Carbon.Testing;

namespace Carbon.Maps.Tests;

/// <summary>Small worlds made by hand, one for each thing that may stand between a hand and what it wants.</summary>
internal static class HandGround
{
    public const float Tile = 32f;

    /// <summary>A flat, bare plain at height 0 round tile (8, 8).</summary>
    public static ChunkWorld2D Plain()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(42UL), tileSize: Tile);
        _ = world.Chunks.GetOrCreate(0, 0).Props.RemoveAll(static _ => true);
        for (int y = 0; y <= 16; y++)
        {
            for (int x = 0; x <= 16; x++)
            {
                world.Lay(x, y, height: 0);
            }
        }

        return world;
    }

    public static void Lay(this ChunkWorld2D world, int x, int y, byte height, bool rock = false, BiomeKind biome = BiomeKind.LushPlains) =>
        world.LayTile(x, y, new MapTile(biome, 0.5f, 0.5f, 0.5f, rock, 0, height));

    /// <summary>A ledge of height 1: the columns from <paramref name="west"/> on.</summary>
    public static ChunkWorld2D Ledge(this ChunkWorld2D world, int west)
    {
        for (int y = 0; y <= 16; y++)
        {
            for (int x = west; x <= 16; x++)
            {
                world.Lay(x, y, height: 1);
            }
        }

        return world;
    }

    /// <summary>
    /// A ledge of height 1 north-west of tile (5, 5), whose south-east corner is cut away: the ground there is low.
    /// </summary>
    public static ChunkWorld2D CutCorner(this ChunkWorld2D world)
    {
        for (int y = 0; y <= 5; y++)
        {
            for (int x = 0; x <= 5; x++)
            {
                world.Lay(x, y, height: 1);
            }
        }

        return world;
    }

    public static ChunkWorld2D With(this ChunkWorld2D world, StructureKind kind, params (int X, int Y)[] tiles)
    {
        foreach ((int x, int y) in tiles)
        {
            world.Buildings.ForcePlaceStructure(x, y, kind);
        }

        return world;
    }

    public static ChunkWorld2D OpenedDoor(this ChunkWorld2D world, params (int X, int Y)[] tiles)
    {
        foreach ((int x, int y) in tiles)
        {
            world.Buildings.ForcePlaceStructure(x, y, StructureKind.WoodDoor);
            if (!world.Buildings.SetDoorState(x, y, DoorState.HoldOpen, out _))
            {
                throw new InvalidOperationException("The door did not open.");
            }
        }

        return world;
    }

    public static ChunkWorld2D Prop(this ChunkWorld2D world, MapPropKind kind, int x, int y)
    {
        Vector2 centre = Centre(x, y);
        world.Chunks.GetOrCreate(0, 0).Props.Add(MapProp.Create(kind, x, y, centre.X, centre.Y, 14f, isSolid: true, 0u, 0u, 1f));
        return world;
    }

    public static Vector2 Centre(int x, int y) => new((x + 0.5f) * Tile, (y + 0.5f) * Tile);
}
