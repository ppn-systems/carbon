// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.App.Rendering.World.Weathering.Trails;

/// <summary>
/// Where puddles lie: each square of the world, 4 by 4 tiles, holds at most one, chosen by its hash, and only where the
/// whole box of it is open, level land with nothing built but paving and no water.
/// </summary>
internal static class PuddlePlaces
{
    /// <summary>The side of a square, in tiles.</summary>
    public const int SquareTiles = 4;

    private const float Flattest = 0.34f;
    private const float Roundest = 0.55f;
    private const float Narrowest = 1f;
    private const float Widest = 3f;
    private const float ShareOfSquares = 0.5f;

    /// <summary>Gets the puddle of the square (<paramref name="sx"/>, <paramref name="sy"/>), if it has one.</summary>
    public static bool TryFind(ChunkWorld2D world, int sx, int sy, out PuddleSpot spot)
    {
        ArgumentNullException.ThrowIfNull(world);
        float tileSize = world.TileSize;
        float side = SquareTiles * tileSize;
        float width = tileSize * float.Lerp(Narrowest, Widest, WeatherHash.Share(sx, sy, 11u));
        int columns = (int)MathF.Round(width / PuddleSpot.Cell);
        int rows = (int)MathF.Round(columns * float.Lerp(Flattest, Roundest, WeatherHash.Share(sx, sy, 15u)));
        Vector2 size = new Vector2(columns, rows) * PuddleSpot.Cell;
        float left = (sx * side) + ((side - size.X) * WeatherHash.Share(sx, sy, 12u));
        float top = (sy * side) + ((side - size.Y) * WeatherHash.Share(sx, sy, 13u));
        spot = new PuddleSpot(
            new Vector2(MathF.Floor(left / PuddleSpot.Cell), MathF.Floor(top / PuddleSpot.Cell)) * PuddleSpot.Cell,
            columns,
            rows,
            WeatherHash.Of(sx, sy, 14u));

        int middleX = (int)MathF.Floor(spot.Middle.X / tileSize);
        int middleY = (int)MathF.Floor(spot.Middle.Y / tileSize);
        MapTile middle = world.Ground.PeekTile(middleX, middleY);
        // A swamp holds one in every square.
        if (WeatherHash.Share(sx, sy, 10u) >= (middle.Biome == BiomeKind.MistySwamp ? 1f : ShareOfSquares))
        {
            return false;
        }

        int lastX = (int)MathF.Floor((spot.Corner.X + size.X) / tileSize);
        int lastY = (int)MathF.Floor((spot.Corner.Y + size.Y) / tileSize);
        for (int ty = (int)MathF.Floor(spot.Corner.Y / tileSize); ty <= lastY; ty++)
        {
            for (int tx = (int)MathF.Floor(spot.Corner.X / tileSize); tx <= lastX; tx++)
            {
                if (!Holds(world, tx, ty, middle.HeightLevel))
                {
                    return false;
                }
            }
        }

        spot = spot with { Grassy = IsGrass(middle.Biome) && !world.Buildings.TryGetStructure(middleX, middleY, out _) };
        return true;
    }

    private static bool IsGrass(BiomeKind ground) => ground is BiomeKind.LushPlains or BiomeKind.AncientForest
        or BiomeKind.TropicalJungle or BiomeKind.Savanna or BiomeKind.BlossomWoods;

    private static bool Holds(ChunkWorld2D world, int tx, int ty, byte level)
    {
        MapTile tile = world.Ground.PeekTile(tx, ty);
        if (!tile.IsDryGround || tile.HeightLevel != level || SnowLand.Is(tile.Biome)
            || tile.Biome is BiomeKind.DuneDesert or BiomeKind.BeachSand or BiomeKind.VolcanicAshland
            || BiomeLand.IsUnderground(tile.Biome))
        {
            return false;
        }

        return !world.Buildings.Roofs.IsRoofedAt(tx, ty)
            && (!world.Buildings.TryGetStructure(tx, ty, out StructureTile built) || built.Category == StructureCategory.Floor);
    }
}
