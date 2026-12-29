// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Carbon.Maps.Landmarks;

namespace Carbon.Maps.Data;

/// <summary>
/// A uniform 32x32 tile chunk representing a local segment of the procedural world.
/// Optimized with bit-shift math and object pooling reusability.
/// </summary>
public sealed class Chunk2D
{
    /// <summary>
    /// Dimension width and height of each chunk in tiles.
    /// </summary>
    public const int Size = 32;

    /// <summary>
    /// Bit-shift count corresponding to 32 (2^5 = 32).
    /// </summary>
    public const int SizeBits = 5;

    /// <summary>
    /// Bitmask for fast local coordinate modulo (31).
    /// </summary>
    public const int SizeMask = 31;

    private int _chunkX;
    private int _chunkY;
    private readonly MapTile[] _tiles = new MapTile[Size * Size];

    private readonly List<PointOfInterest> _pointsOfInterest = new();
    private readonly ReadOnlyCollection<PointOfInterest> _pointsOfInterestView;

    /// <summary>Gets the physical and decorative props positioned within this chunk.</summary>
    public ChunkProps Props { get; } = new();

    /// <summary>
    /// Gets the horizontal chunk coordinate in chunk space.
    /// </summary>
    public int ChunkX => _chunkX;

    /// <summary>
    /// Gets the vertical chunk coordinate in chunk space.
    /// </summary>
    public int ChunkY => _chunkY;

    /// <summary>
    /// Gets the unique 64-bit packed hash key identifying this chunk.
    /// </summary>
    public long Key => PackKey(this.ChunkX, this.ChunkY);

    /// <summary>
    /// Packs 2D chunk grid coordinates into a unique 64-bit long integer.
    /// </summary>
    public static long PackKey(int chunkX, int chunkY) => TileKey.Pack(chunkX, chunkY);

    /// <summary>
    /// Unpacks a 64-bit packed chunk key back into (chunkX, chunkY) coordinates.
    /// </summary>
    public static (int X, int Y) UnpackKey(long key) => TileKey.Unpack(key);

    /// <summary>
    /// Initializes a new instance of the <see cref="Chunk2D"/> class.
    /// </summary>
    /// <param name="chunkX">Chunk X coordinate.</param>
    /// <param name="chunkY">Chunk Y coordinate.</param>
    public Chunk2D(int chunkX, int chunkY)
    {
        _chunkX = chunkX;
        _chunkY = chunkY;
        _pointsOfInterestView = _pointsOfInterest.AsReadOnly();
    }

    /// <summary>Gets the points of interest whose centre lies in this chunk.</summary>
    public ReadOnlyCollection<PointOfInterest> PointsOfInterest => _pointsOfInterestView;

    /// <summary>Adds a point of interest centred in this chunk.</summary>
    /// <param name="poi">The point of interest.</param>
    public void AddPointOfInterest(in PointOfInterest poi) => _pointsOfInterest.Add(poi);

    /// <summary>
    /// Converts a continuous world tile coordinate to its corresponding chunk coordinate.
    /// </summary>
    public static int ToChunkCoord(int tileCoord) => tileCoord >> SizeBits;

    /// <summary>
    /// Converts a continuous world tile coordinate to its local chunk tile coordinate [0..31].
    /// </summary>
    public static int ToLocalCoord(int tileCoord) => tileCoord & SizeMask;

    /// <summary>
    /// Re-initializes this chunk instance for a new chunk coordinate (object pooling reuse).
    /// </summary>
    public void Reset(int chunkX, int chunkY)
    {
        _chunkX = chunkX;
        _chunkY = chunkY;
        this.Props.Reset();
        _pointsOfInterest.Clear();
        Array.Clear(_tiles, 0, _tiles.Length);
    }

    // Becomes the source as the seed made it, its ground and points of interest included, without its prop edits.
    // The source was sealed after it was made; no reader holds this chunk yet.
    internal void CopyMadeFrom(Chunk2D source)
    {
        _chunkX = source._chunkX;
        _chunkY = source._chunkY;
        this.Props.CopyMadeFrom(source.Props);
        _pointsOfInterest.Clear();
        _pointsOfInterest.AddRange(source._pointsOfInterest);
        Array.Copy(source._tiles, _tiles, _tiles.Length);
    }

    /// <summary>
    /// Calculates the 2D world bounding box of this chunk.
    /// </summary>
    public void GetBounds(float tileSize, out float minX, out float minY, out float maxX, out float maxY)
    {
        float chunkSizeWorld = Size * tileSize;
        minX = _chunkX * chunkSizeWorld;
        minY = _chunkY * chunkSizeWorld;
        maxX = minX + chunkSizeWorld;
        maxY = minY + chunkSizeWorld;
    }

    /// <summary>
    /// Retrieves a tile at the local chunk coordinates [0..31, 0..31].
    /// </summary>
    public ref readonly MapTile GetTile(int localX, int localY)
    {
        EnsureInBounds(localX, localY);
        return ref _tiles[(localY * Size) + localX];
    }

    /// <summary>
    /// Sets a tile at the local chunk coordinates [0..31, 0..31].
    /// </summary>
    public void SetTile(int localX, int localY, in MapTile tile)
    {
        EnsureInBounds(localX, localY);
        int bit = (localY * Size) + localX;
        _tiles[bit] = tile;
    }

    private static void EnsureInBounds(int localX, int localY)
    {
        if ((uint)localX >= Size || (uint)localY >= Size)
        {
            throw new ArgumentOutOfRangeException(
                $"Chunk coordinates ({localX}, {localY}) must be within [0, {Size - 1}].");
        }
    }
}
