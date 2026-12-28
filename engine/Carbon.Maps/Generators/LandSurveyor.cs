// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;

namespace Carbon.Maps.Generators;

/// <summary>Surveys the land of a world that has not been made yet, by the rules the world will be made with.</summary>
public static class LandSurveyor
{
    /// <summary>The cells along one edge of the usual survey.</summary>
    public const int DefaultSide = 320;

    /// <summary>The tiles between two cells of the usual survey: with <see cref="DefaultSide"/> it is 3,200 tiles across.</summary>
    public const int DefaultTilesPerCell = 10;

    /// <summary>Surveys the square around the landing place of <paramref name="settings"/>.</summary>
    /// <param name="settings">The world's settings.</param>
    /// <param name="cancellationToken">Gives the survey up, between two rows.</param>
    /// <param name="side">The cells along one edge.</param>
    /// <param name="tilesPerCell">The tiles between two cells.</param>
    public static LandSurvey Survey(
        WorldGenerationConfig settings,
        CancellationToken cancellationToken,
        int side = DefaultSide,
        int tilesPerCell = DefaultTilesPerCell)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(side);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(tilesPerCell);
        cancellationToken.ThrowIfCancellationRequested();

        ProceduralWorldGenerator generator = new(settings);
        (int X, int Y) landing = generator.SpawnTile;
        MapTile[] tiles = new MapTile[side * side];
        for (int row = 0; row < side; row++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int worldY = landing.Y + ((row - (side / 2)) * tilesPerCell);
            for (int column = 0; column < side; column++)
            {
                tiles[(row * side) + column] = generator.SampleClimateTile(landing.X + ((column - (side / 2)) * tilesPerCell), worldY);
            }
        }

        float[] coast = CoastDistances(tiles, side, tilesPerCell);
        Deepen(tiles, coast);
        return new LandSurvey(side, tilesPerCell, landing, tiles, coast);
    }

    // Two sweeps over the square carry the distance to the nearest land from cell to cell, diagonals counted as longer.
    private static float[] CoastDistances(MapTile[] tiles, int side, int tilesPerCell)
    {
        float[] distance = new float[tiles.Length];
        for (int i = 0; i < tiles.Length; i++)
        {
            distance[i] = tiles[i].Biome == BiomeKind.ShallowWater ? float.MaxValue : 0f;
        }

        float straight = tilesPerCell;
        float diagonal = tilesPerCell * MathF.Sqrt(2f);
        for (int row = 0; row < side; row++)
        {
            for (int column = 0; column < side; column++)
            {
                Reach(distance, side, column, row, column - 1, row, straight);
                Reach(distance, side, column, row, column, row - 1, straight);
                Reach(distance, side, column, row, column - 1, row - 1, diagonal);
                Reach(distance, side, column, row, column + 1, row - 1, diagonal);
            }
        }

        for (int row = side - 1; row >= 0; row--)
        {
            for (int column = side - 1; column >= 0; column--)
            {
                Reach(distance, side, column, row, column + 1, row, straight);
                Reach(distance, side, column, row, column, row + 1, straight);
                Reach(distance, side, column, row, column + 1, row + 1, diagonal);
                Reach(distance, side, column, row, column - 1, row + 1, diagonal);
            }
        }

        return distance;
    }

    private static void Reach(float[] distance, int side, int column, int row, int fromColumn, int fromRow, float step)
    {
        if ((uint)fromColumn < (uint)side && (uint)fromRow < (uint)side)
        {
            ref float here = ref distance[(row * side) + column];
            here = MathF.Min(here, distance[(fromRow * side) + fromColumn] + step);
        }
    }

    // The sea deepens with the distance from the coast, as the generator has it (ADR-032).
    private static void Deepen(MapTile[] tiles, float[] coast)
    {
        for (int i = 0; i < tiles.Length; i++)
        {
            if (tiles[i].Biome == BiomeKind.ShallowWater)
            {
                float depth = WaterDepth.SeaDepthAtCoastDistance(coast[i]);
                tiles[i] = tiles[i] with { Biome = WaterDepth.BiomeFor(WaterDepth.TierOf(depth)), Elevation = WaterDepth.ToElevation(depth) };
            }
        }
    }
}
