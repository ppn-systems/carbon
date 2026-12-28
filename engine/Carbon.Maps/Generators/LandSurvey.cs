// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;

namespace Carbon.Maps.Generators;

/// <summary>
/// The land around a balloon's landing place, one tile out of every <see cref="TilesPerCell"/> in both directions, without
/// rivers and buildings. Row 0 is the north edge.
/// </summary>
public sealed class LandSurvey
{
    private readonly MapTile[] _tiles;
    private readonly float[] _coast;

    internal LandSurvey(int side, int tilesPerCell, (int X, int Y) landing, MapTile[] tiles, float[] coast)
    {
        this.Side = side;
        this.TilesPerCell = tilesPerCell;
        this.Landing = landing;
        _tiles = tiles;
        _coast = coast;
    }

    /// <summary>Gets the cells along one edge of the square.</summary>
    public int Side { get; }

    /// <summary>Gets the tiles between two neighbouring cells.</summary>
    public int TilesPerCell { get; }

    /// <summary>Gets the tile the balloon from Skyhaven lands beside; it lies in the middle cell.</summary>
    public (int X, int Y) Landing { get; }

    /// <summary>Gets the tile of a cell. Water is shallow water near the coast and deep ocean far from it.</summary>
    public ref readonly MapTile TileAt(int column, int row) => ref _tiles[(row * this.Side) + column];

    /// <summary>Gets how far a water cell lies from the nearest land, in tiles; zero on land.</summary>
    public float CoastDistanceAt(int column, int row) => _coast[(row * this.Side) + column];

    /// <summary>Gets the world tile a cell was sampled from.</summary>
    public (int X, int Y) WorldTileOf(int column, int row) =>
        (this.Landing.X + ((column - (this.Side / 2)) * this.TilesPerCell), this.Landing.Y + ((row - (this.Side / 2)) * this.TilesPerCell));

    /// <summary>Gets the lands, water aside, that cover most of the square: the widest first.</summary>
    public BiomeKind[] WidestLands(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        int[] cells = new int[(int)BiomeKind.Cavern + 1];
        foreach (ref readonly MapTile tile in _tiles.AsSpan())
        {
            cells[(int)tile.Biome]++;
        }

        cells[(int)BiomeKind.DeepOcean] = 0;
        cells[(int)BiomeKind.ShallowWater] = 0;
        List<BiomeKind> widest = new(count);
        while (widest.Count < count)
        {
            int best = 0;
            for (int i = 1; i < cells.Length; i++)
            {
                best = cells[i] > cells[best] ? i : best;
            }

            if (cells[best] == 0)
            {
                break;
            }

            widest.Add((BiomeKind)best);
            cells[best] = 0;
        }

        return [.. widest];
    }
}
