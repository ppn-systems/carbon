// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Maps.Settlements;
using Carbon.Primitives.Hashing;
using Carbon.Primitives.Math;
using Carbon.Primitives.Random;

namespace Carbon.Maps.Landmarks.Places;

/// <summary>
/// Where the places of one kind stand and what they are built of (ADR-212 D1). The land is cut into cells; a cell tries
/// a fixed number of hashed tiles and keeps the first that fits, so the answer comes from the public seed alone and no
/// order of generation changes it. A kind of place is one subclass: where it fits and what it is built of.
/// </summary>
public abstract class PlaceSites
{
    private const int MaxCachedCells = 2048;

    private readonly ulong _seed;
    private readonly SiteCache<PlaceSite> _cells = new(MaxCachedCells);

    private protected PlaceSites(ulong seed, PlaceKind kind, int cellTiles, int cellMargin, int reach, ulong salt)
    {
        _seed = seed ^ salt;
        this.Kind = kind;
        this.CellTiles = cellTiles;
        this.CellMargin = cellMargin;
        this.Reach = reach;
    }

    /// <summary>Gets the kind of the places.</summary>
    public PlaceKind Kind { get; }

    /// <summary>Gets the edge of a cell in tiles.</summary>
    public int CellTiles { get; }

    /// <summary>Gets the tiles from every border of its cell a place keeps.</summary>
    public int CellMargin { get; }

    /// <summary>Gets the farthest a piece of a place lies from its tile, in tiles.</summary>
    public int Reach { get; }

    private int Span => this.CellTiles - (2 * this.CellMargin);

    /// <summary>Gets the cell of a world tile.</summary>
    public (int CellX, int CellY) CellOfTile(int tileX, int tileY) =>
        (DeterministicMath.FloorDiv(tileX, this.CellTiles), DeterministicMath.FloorDiv(tileY, this.CellTiles));

    /// <summary>Gets whether a place of the cell could stand within <paramref name="reach"/> tiles of the rectangle.</summary>
    public bool CouldStandNear(int cellX, int cellY, int minX, int minY, int maxX, int maxY, int reach)
    {
        long lowX = ((long)cellX * this.CellTiles) + this.CellMargin;
        long lowY = ((long)cellY * this.CellTiles) + this.CellMargin;
        return maxX >= lowX - reach && minX <= lowX + this.Span - 1 + reach &&
            maxY >= lowY - reach && minY <= lowY + this.Span - 1 + reach;
    }

    /// <summary>Gets the place of a cell, resolving it when it is not known.</summary>
    public PlaceSite GetCell(int cellX, int cellY) =>
        _cells.TryGet(cellX, cellY, out PlaceSite cached) ? cached : this.ComputeCell(cellX, cellY);

    /// <summary>Gets the place of a cell already resolved. Resolves nothing and waits for nothing.</summary>
    public bool TryPeekCell(int cellX, int cellY, out PlaceSite site) =>
        _cells.TryGetFinished(cellX, cellY, out site) && site.Exists;

    /// <summary>Finds the nearest place within <paramref name="cellRadius"/> cells of a tile.</summary>
    public bool TryFindNearest(int fromX, int fromY, int cellRadius, out PlaceSite nearest) =>
        SiteSearch.TryFindNearest(
            this.CellTiles, fromX, fromY, cellRadius, this.GetCell,
            static site => site.Exists ? (site.TileX, site.TileY) : null, out nearest);

    /// <summary>Gets whether a place of this kind stands nearer than <paramref name="distance"/> tiles to the tile.</summary>
    internal bool IsWithin(int tileX, int tileY, int distance)
    {
        (int firstX, int firstY) = this.CellOfTile(tileX - distance, tileY - distance);
        (int lastX, int lastY) = this.CellOfTile(tileX + distance, tileY + distance);
        for (int cellY = firstY; cellY <= lastY; cellY++)
        {
            for (int cellX = firstX; cellX <= lastX; cellX++)
            {
                if (!this.CouldStandNear(cellX, cellY, tileX, tileY, tileX, tileY, distance))
                {
                    continue;
                }

                PlaceSite site = this.GetCell(cellX, cellY);
                long dx = site.TileX - (long)tileX;
                long dy = site.TileY - (long)tileY;
                if (site.Exists && (dx * dx) + (dy * dy) < (long)distance * distance)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Gets whether the tile is ground the place clears of what grows.</summary>
    public abstract bool Covers(in PlaceSite site, int tileX, int tileY);

    /// <summary>Appends every structure tile of the place, walls and floors before what stands on them.</summary>
    public abstract void Expand(in PlaceSite site, List<VillagePlacement> output);

    /// <summary>Gets how many times a cell's tiles are gone through, the most wanted ground first.</summary>
    private protected virtual int Passes => 1;

    /// <summary>Gets how many tiles of a cell are tried on one pass.</summary>
    private protected virtual int Candidates => 640;

    /// <summary>Gets whether a place of this kind can stand on the tile, on one pass through the cell's tiles.</summary>
    private protected abstract bool Fits(int tileX, int tileY, int pass);

    /// <summary>
    /// Tries a hashed tile. A kind that stands on a line, such as a shore, moves the tile to where it fits and says in
    /// the variant which way it lies.
    /// </summary>
    private protected virtual bool TryFit(ref int tileX, ref int tileY, ref byte variant, int pass) => this.Fits(tileX, tileY, pass);

    /// <summary>Gets whether a cell is cached or being computed.</summary>
    internal bool HasCell(int cellX, int cellY) => _cells.Contains(cellX, cellY);

    // Apart from GetCell so that its closure is allocated only on a miss.
    private PlaceSite ComputeCell(int cellX, int cellY) =>
        _cells.GetOrCompute(cellX, cellY, () => this.Resolve(cellX, cellY));

    private PlaceSite Resolve(int cellX, int cellY)
    {
        for (int pass = 0; pass < this.Passes; pass++)
        {
            DeterministicRandom rng = new(SpatialHash.MixCell(_seed, cellX, cellY));
            for (int candidate = 0; candidate < this.Candidates; candidate++)
            {
                int x = (cellX * this.CellTiles) + this.CellMargin + rng.NextInt(0, this.Span);
                int y = (cellY * this.CellTiles) + this.CellMargin + rng.NextInt(0, this.Span);
                byte variant = (byte)rng.NextInt(0, 4);
                if (this.TryFit(ref x, ref y, ref variant, pass))
                {
                    return new PlaceSite(true, x, y, variant);
                }
            }
        }

        return default;
    }
}
