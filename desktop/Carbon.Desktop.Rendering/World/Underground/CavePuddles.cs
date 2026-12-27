// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Terrain.Underground;
using Carbon.Desktop.Rendering.World.Weathering;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Underground;

/// <summary>
/// Where the still shallow water of a cave lies: at most one to a square of twelve tiles, on flat bare floor, on no ledge,
/// trap, vein or portal. A picture only: the rules know no water here.
/// </summary>
internal static class CavePuddles
{
    /// <summary>The side of a square that holds at most one puddle, in tiles.</summary>
    public const int Square = 12;

    private const uint Salt = 59u;

    /// <summary>Gets the puddle of a square, if it has one.</summary>
    public static bool TryFind(ChunkWorld2D world, int squareX, int squareY, out PuddleSpot spot)
    {
        ArgumentNullException.ThrowIfNull(world);
        uint draw = CellHash.Of(squareX, squareY, Salt);
        int tileX = (squareX * Square) + 2 + (int)(draw % (Square - 4u));
        int tileY = (squareY * Square) + 2 + (int)((draw >> 8) % (Square - 4u));

        // It lies over three tiles by two, and the floor round it is open and level.
        for (int y = tileY - 1; y <= tileY + 2; y++)
        {
            for (int x = tileX - 1; x <= tileX + 3; x++)
            {
                if (!IsBare(world, x, y))
                {
                    spot = default;
                    return false;
                }
            }
        }

        float tileSize = world.TileSize;
        int columns = 32 + (int)((draw >> 16) % 3u * 8u);
        spot = new PuddleSpot(new Vector2(tileX * tileSize, (tileY * tileSize) + 9f), columns, columns / 2, draw);
        return true;
    }

    private static bool IsBare(ChunkWorld2D world, int tileX, int tileY)
    {
        MapTile tile = world.Ground.PeekTile(tileX, tileY);
        return !tile.IsSolid && tile.HeightLevel == 0 && HoldsWater(UndergroundPlaces.At(world.Generator, tileX, tileY)) &&
            !world.Buildings.TryGetStructure(tileX, tileY, out _) && !world.Props.TryPeekPropAt(tileX, tileY, out _);
    }

    // Water stands in a cave, but not in the dry sand nor over the embers.
    private static bool HoldsWater(UndergroundSpot spot) =>
        spot.Place == UndergroundPlace.Cave && spot.Mine is not (MineKind.Sand or MineKind.Ember);
}
