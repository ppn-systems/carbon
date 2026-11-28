// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Settlements;
using Carbon.Primitives.Hashing;
using Carbon.Primitives.Math;

namespace Carbon.Maps.Landmarks;

/// <summary>A point of interest being laid out: its centre, terrain access and the pieces placed so far.</summary>
public sealed class LandmarkPlanContext
{
    /// <summary>One pixel in tile units (pieces are sized in sprite pixels).</summary>
    public const float Px = 1f / 32f;

    private readonly ITileSource _tiles;
    private readonly Func<int, int, bool>? _isRoad;
    private readonly Roads.RoadNetwork? _roads;
    private readonly List<LandmarkPiece> _pieces = new();
    private readonly List<LandmarkField> _fields = new();
    private readonly List<VillagePlot> _plots = new();
    private readonly List<LandmarkPath> _paths = new();
    private readonly List<(int X, int Y)> _paved = new();

    internal LandmarkPlanContext(in PointOfInterest poi, ITileSource tiles, StructureCatalog structures, Func<int, int, bool>? isRoad = null, Roads.RoadNetwork? roads = null)
    {
        _tiles = tiles;
        this.Structures = structures;
        _isRoad = isRoad;
        _roads = roads;
        this.Poi = poi;
        this.CenterX = poi.TileX + 0.5f;
        this.CenterY = poi.TileY + 0.5f;
        this.Radius = poi.Radius;
        this.Level = tiles.SampleTile(poi.TileX, poi.TileY).HeightLevel;
        this.Seed = SpatialHash.Hash(0x1A2B3C4D5E6F7081UL, poi.TileX, poi.TileY);
    }

    /// <summary>Gets the point of interest.</summary>
    public PointOfInterest Poi { get; }

    /// <summary>Gets the centre X in tiles.</summary>
    public float CenterX { get; }

    /// <summary>Gets the centre Y in tiles.</summary>
    public float CenterY { get; }

    /// <summary>Gets the footprint radius in tiles.</summary>
    public float Radius { get; }

    /// <summary>Gets the height level of the site.</summary>
    public byte Level { get; }

    /// <summary>Gets the layout seed.</summary>
    public ulong Seed { get; }

    /// <summary>Gets the building catalog (<c>structures.json</c>) whose footprints size village furniture.</summary>
    public StructureCatalog Structures { get; }

    /// <summary>Gets the pieces placed so far.</summary>
    public IReadOnlyList<LandmarkPiece> Pieces => _pieces;

    /// <summary>Gets the village building plots placed so far.</summary>
    public IReadOnlyList<VillagePlot> Plots => _plots;

    /// <summary>Adds a structure.</summary>
    public void Add(LandmarkPiece piece) => _pieces.Add(piece);

    /// <summary>Adds a village building plot (built from real building-grid structures, ADR-025).</summary>
    public void Add(VillagePlot plot) => _plots.Add(plot);

    /// <summary>Adds the centre line of a street or a door path.</summary>
    public void Add(LandmarkPath path) => _paths.Add(path);

    /// <summary>Adds a world tile the server paves with a floor structure.</summary>
    public void AddPaved(int tileX, int tileY) => _paved.Add((tileX, tileY));

    /// <summary>Returns whether a rectangle (tile units) comes within <paramref name="margin"/> of a dirt path's edge.</summary>
    public bool NearPath(float minX, float minY, float maxX, float maxY, float margin)
    {
        foreach (LandmarkPath p in _paths)
        {
            float reach = (p.Width * 0.5f) + margin;
            float length = MathF.Sqrt(((p.X1 - p.X0) * (p.X1 - p.X0)) + ((p.Y1 - p.Y0) * (p.Y1 - p.Y0)));
            int steps = Math.Max(1, (int)MathF.Ceiling(length * 4f));
            for (int k = 0; k <= steps; k++)
            {
                float t = k / (float)steps;
                float px = p.X0 + ((p.X1 - p.X0) * t);
                float py = p.Y0 + ((p.Y1 - p.Y0) * t);
                float ex = Math.Clamp(px, minX, maxX) - px;
                float ey = Math.Clamp(py, minY, maxY) - py;
                if ((ex * ex) + (ey * ey) <= reach * reach)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Samples the pure terrain at a world tile.</summary>
    public MapTile SampleTile(int tileX, int tileY) => _tiles.SampleTile(tileX, tileY);

    /// <summary>Returns whether a road or bridge runs over a world tile (always <c>false</c> without a road network).</summary>
    public bool IsRoad(int tileX, int tileY) => _isRoad?.Invoke(tileX, tileY) ?? false;

    /// <summary>
    /// Marks the road and bridge tiles of a rectangle (row-major, <paramref name="width"/> per row). Uses the road network
    /// in one pass when there is one, else <see cref="IsRoad"/> per tile.
    /// </summary>
    public void RasterizeRoads(int minX, int minY, int width, int height, Span<bool> output)
    {
        if (_roads is not null)
        {
            _roads.Rasterize(minX, minY, width, height, output);
            return;
        }

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                output[(y * width) + x] = this.IsRoad(minX + x, minY + y);
            }
        }
    }

    /// <summary>Returns whether a world tile is dry, flat ground at the site's level.</summary>
    public bool IsBuildableTile(int tileX, int tileY)
    {
        MapTile t = _tiles.SampleTile(tileX, tileY);
        return !t.IsSolid && t.HeightLevel == this.Level && t.Biome is not (BiomeType.ShallowWater or BiomeType.DeepOcean);
    }

    /// <summary>
    /// Returns whether the tile rectangle, grown by <paramref name="margin"/> tiles, touches a placed village plot.
    /// </summary>
    public bool OverlapsPlot(int minX, int minY, int maxX, int maxY, int margin)
    {
        foreach (VillagePlot p in _plots)
        {
            if (minX - margin <= p.OriginX + p.Width - 1 && maxX + margin >= p.OriginX &&
                minY - margin <= p.OriginY + p.Height - 1 && maxY + margin >= p.OriginY)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Adds a crop field.</summary>
    public void Add(LandmarkField field) => _fields.Add(field);

    /// <summary>Deterministic 32-bit hash of the layout seed and an index.</summary>
    public uint Hash(int i) => SpatialHash.Hash32(this.Seed, i, 0, 0x4C41594FUL);

    /// <summary>Deterministic value in [0, 1] from the layout seed and an index.</summary>
    public float Hash01(int i) => (this.Hash(i) & 0xFFFF) / 65535f;

    /// <summary>Returns whether a footprint stands on dry ground at the site's level (no rivers, no cliff edges).</summary>
    public bool IsBuildable(float x, float y, float width)
    {
        for (int i = -2; i <= 2; i++)
        {
            for (int j = 0; j <= 3; j++)
            {
                int tx = (int)MathF.Floor(x + (i * width * 0.25f));
                int ty = (int)MathF.Floor(y - (j * LandmarkPiece.HouseDepthTiles / 3f));
                MapTile t = _tiles.SampleTile(tx, ty);
                if (t.IsSolid || t.HeightLevel != this.Level || t.Biome is BiomeType.ShallowWater or BiomeType.DeepOcean)
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>Returns whether a spot lies within <paramref name="clearance"/> of a placed piece.</summary>
    public bool Overlaps(float x, float y, float clearance)
    {
        foreach (LandmarkPiece piece in _pieces)
        {
            float dx = piece.X - x;
            float dy = piece.Y - y;
            if ((dx * dx) + (dy * dy) < clearance * clearance)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Deterministic sine (identical on every platform).</summary>
    public static float Sin(float a) => DeterministicMath.Sin(a);

    /// <summary>Deterministic cosine (identical on every platform).</summary>
    public static float Cos(float a) => DeterministicMath.Cos(a);

    internal LandmarkLayout ToLayout() => new([.. _pieces], [.. _fields], [.. _plots], [.. _paths], [.. _paved]);
}
