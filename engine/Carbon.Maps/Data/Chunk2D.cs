// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Runtime.InteropServices;
using System.Threading;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Props;
using Carbon.Physics.Obstacles;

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

    /// <summary>The stream the streamer last found keeping this chunk; only a shortcut, always checked (0 = none).</summary>
    internal ulong KeeperHint;
    private readonly List<MapProp> _props = new();
    private readonly ReadOnlyCollection<MapProp> _propsView;
    private readonly List<MapProp> _solidProps = new();
    private readonly ReadOnlyCollection<MapProp> _solidPropsView;

    // The collision circle of each entry of _solidProps, same order, for the collision and raycast loops.
    private readonly List<PropCircle> _solidCircles = new();
    private readonly List<PointOfInterest> _pointsOfInterest = new();
    private readonly ReadOnlyCollection<PointOfInterest> _pointsOfInterestView;

    // One bit per tile: set when at least one colliding prop occupies the tile (O(1) walkability lookups).
    private readonly ulong[] _solidPropMask = new ulong[Size * Size / 64];

    // One bit per tile: set when any active (non-destroyed) prop occupies the tile, including non-solid forage/flora.
    private readonly ulong[] _activePropMask = new ulong[Size * Size / 64];

    // O(1) lookup from local tile index to the first prop index in _props (-1 when empty).
    private readonly short[] _propIndexByTile = new short[Size * Size];

    /// <summary>
    /// Gets the physical and decorative props positioned within this chunk.
    /// Mutate through <see cref="AddProp"/>, <see cref="SetProp"/> and <see cref="ClearProps"/> so the
    /// solid-prop index stays in sync.
    /// </summary>
    public ReadOnlyCollection<MapProp> Props => _propsView;

    /// <summary>Gets only props with active physical collision in this chunk (subset of <see cref="Props"/>).</summary>
    public ReadOnlyCollection<MapProp> SolidProps => _solidPropsView;

    /// <summary>Gets the collision circle of each of <see cref="SolidProps"/>, in the same order.</summary>
    internal ReadOnlySpan<PropCircle> SolidCircles => CollectionsMarshal.AsSpan(_solidCircles);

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
    public static long PackKey(int chunkX, int chunkY) =>
        ((long)chunkX << 32) | (uint)chunkY;

    /// <summary>
    /// Unpacks a 64-bit packed chunk key back into (chunkX, chunkY) coordinates.
    /// </summary>
    public static (int X, int Y) UnpackKey(long key) =>
        ((int)(key >> 32), (int)(key & 0xFFFFFFFF));

    /// <summary>
    /// Initializes a new instance of the <see cref="Chunk2D"/> class.
    /// </summary>
    /// <param name="chunkX">Chunk X coordinate.</param>
    /// <param name="chunkY">Chunk Y coordinate.</param>
    public Chunk2D(int chunkX, int chunkY)
    {
        _chunkX = chunkX;
        _chunkY = chunkY;
        _propsView = _props.AsReadOnly();
        _solidPropsView = _solidProps.AsReadOnly();
        _pointsOfInterestView = _pointsOfInterest.AsReadOnly();
        Array.Fill(_propIndexByTile, (short)-1);
    }

    /// <summary>Gets the points of interest whose centre lies in this chunk.</summary>
    public ReadOnlyCollection<PointOfInterest> PointsOfInterest => _pointsOfInterestView;

    /// <summary>Adds a point of interest centred in this chunk.</summary>
    /// <param name="poi">The point of interest.</param>
    public void AddPointOfInterest(in PointOfInterest poi) => _pointsOfInterest.Add(poi);

    /// <summary>
    /// Converts a continuous world tile coordinate to its corresponding chunk coordinate.
    /// </summary>
    public static int ToChunkCoord(int tileCoord) =>
        tileCoord >= 0 ? tileCoord >> SizeBits : (tileCoord - SizeMask) / Size;

    /// <summary>
    /// Converts a continuous world tile coordinate to its local chunk tile coordinate [0..31].
    /// </summary>
    public static int ToLocalCoord(int tileCoord) =>
        ((tileCoord % Size) + Size) % Size;

    /// <summary>
    /// Re-initializes this chunk instance for a new chunk coordinate (object pooling reuse).
    /// </summary>
    public void Reset(int chunkX, int chunkY)
    {
        _chunkX = chunkX;
        _chunkY = chunkY;
        _props.Clear();
        _solidProps.Clear();
        _solidCircles.Clear();
        _pointsOfInterest.Clear();
        Array.Clear(_solidPropMask);
        Array.Clear(_activePropMask);
        Array.Fill(_propIndexByTile, (short)-1);
        Array.Clear(_tiles, 0, _tiles.Length);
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

    /// <summary>
    /// Appends a prop to this chunk's collection.
    /// </summary>
    /// <param name="prop">The prop to add.</param>
    public void AddProp(in MapProp prop)
    {
        _props.Add(prop);
        if ((uint)prop.LocalTileX < Size && (uint)prop.LocalTileY < Size)
        {
            int tileIdx = (prop.LocalTileY * Size) + prop.LocalTileX;
            if (_propIndexByTile[tileIdx] < 0)
            {
                _propIndexByTile[tileIdx] = (short)(_props.Count - 1);
            }
        }

        if (prop.HasCollision)
        {
            _solidProps.Add(prop);
            _solidCircles.Add(new PropCircle(prop.CollisionCenter, prop.CollisionRadius));
            this.MarkSolidProp(prop.LocalTileX, prop.LocalTileY);
        }

        if (!prop.Destructibility.IsDestroyed)
        {
            this.MarkActiveProp(prop.LocalTileX, prop.LocalTileY);
        }
    }

    /// <summary>
    /// Replaces the prop at <paramref name="index"/> (e.g. after damage) and refreshes the solid-prop index.
    /// </summary>
    /// <param name="index">Index into <see cref="Props"/>.</param>
    /// <param name="prop">The updated prop.</param>
    public void SetProp(int index, in MapProp prop)
    {
        _props[index] = prop;
        this.RebuildSolidPropMask();
    }

    /// <summary>
    /// Finds the index of the first prop anchored on the given local tile.
    /// </summary>
    /// <param name="localX">Local tile X.</param>
    /// <param name="localY">Local tile Y.</param>
    /// <returns>The prop index, or -1 when the tile has no prop.</returns>
    public int FindPropIndexAt(int localX, int localY) =>
        (uint)localX < Size && (uint)localY < Size
            ? _propIndexByTile[(localY * Size) + localX]
            : -1;

    /// <summary>
    /// Returns whether a colliding prop occupies the given local tile. O(1), allocation-free.
    /// </summary>
    /// <param name="localX">Local tile X.</param>
    /// <param name="localY">Local tile Y.</param>
    /// <returns><c>true</c> when a solid, non-destroyed prop is anchored on the tile.</returns>
    public bool HasSolidPropAt(int localX, int localY)
    {
        if ((uint)localX >= Size || (uint)localY >= Size)
        {
            return false;
        }

        int bit = (localY * Size) + localX;
        return (_solidPropMask[bit >> 6] & (1UL << (bit & 63))) != 0;
    }

    /// <summary>
    /// Returns whether any active (non-destroyed) prop—solid or non-solid—occupies the given local tile. O(1), allocation-free.
    /// </summary>
    /// <param name="localX">Local tile X.</param>
    /// <param name="localY">Local tile Y.</param>
    /// <returns><c>true</c> when a non-destroyed prop is anchored on the tile.</returns>
    public bool HasActivePropAt(int localX, int localY)
    {
        if ((uint)localX >= Size || (uint)localY >= Size)
        {
            return false;
        }

        int bit = (localY * Size) + localX;
        return (_activePropMask[bit >> 6] & (1UL << (bit & 63))) != 0;
    }

    /// <summary>Removes the props matching a predicate and refreshes the solid-prop index.</summary>
    /// <param name="match">Returns <c>true</c> for props to remove.</param>
    /// <returns>The number of props removed.</returns>
    public int RemoveProps(Predicate<MapProp> match)
    {
        int removed = _props.RemoveAll(match);
        if (removed > 0)
        {
            this.RebuildSolidPropMask();
        }

        return removed;
    }

    /// <summary>
    /// Clears all props from this chunk.
    /// </summary>
    public void ClearProps()
    {
        _props.Clear();
        _solidProps.Clear();
        _solidCircles.Clear();
        Array.Clear(_solidPropMask);
        Array.Clear(_activePropMask);
        Array.Fill(_propIndexByTile, (short)-1);
    }

    private void MarkSolidProp(int localX, int localY)
    {
        int px = Math.Clamp(localX, 0, Size - 1);
        int py = Math.Clamp(localY, 0, Size - 1);
        int bit = (py * Size) + px;
        _solidPropMask[bit >> 6] |= 1UL << (bit & 63);
    }

    private void MarkActiveProp(int localX, int localY)
    {
        int px = Math.Clamp(localX, 0, Size - 1);
        int py = Math.Clamp(localY, 0, Size - 1);
        int bit = (py * Size) + px;
        _activePropMask[bit >> 6] |= 1UL << (bit & 63);
    }

    private void RebuildSolidPropMask()
    {
        _solidProps.Clear();
        _solidCircles.Clear();
        Array.Fill(_propIndexByTile, (short)-1);
        Span<ulong> nextSolidMask = stackalloc ulong[_solidPropMask.Length];
        Span<ulong> nextActiveMask = stackalloc ulong[_activePropMask.Length];
        for (int i = 0; i < _props.Count; i++)
        {
            MapProp p = _props[i];
            if ((uint)p.LocalTileX < Size && (uint)p.LocalTileY < Size)
            {
                int tileIdx = (p.LocalTileY * Size) + p.LocalTileX;
                if (_propIndexByTile[tileIdx] < 0)
                {
                    _propIndexByTile[tileIdx] = (short)i;
                }
            }

            if (p.Destructibility.IsDestroyed)
            {
                continue;
            }

            int px = Math.Clamp(p.LocalTileX, 0, Size - 1);
            int py = Math.Clamp(p.LocalTileY, 0, Size - 1);
            int bit = (py * Size) + px;
            int word = bit >> 6;
            ulong flag = 1UL << (bit & 63);

            nextActiveMask[word] |= flag;
            if (p.HasCollision)
            {
                _solidProps.Add(p);
                _solidCircles.Add(new PropCircle(p.CollisionCenter, p.CollisionRadius));
                nextSolidMask[word] |= flag;
            }
        }

        for (int i = 0; i < _solidPropMask.Length; i++)
        {
            Volatile.Write(ref _solidPropMask[i], nextSolidMask[i]);
            Volatile.Write(ref _activePropMask[i], nextActiveMask[i]);
        }
    }

    /// <summary>
    /// Generates a local <see cref="TileObstacleGrid"/> from the solid tiles and physical props within this chunk.
    /// </summary>
    /// <param name="tileSize">Dimension of each tile in world units (e.g. 32f).</param>
    /// <returns>A populated obstacle grid.</returns>
    public TileObstacleGrid ToObstacleGrid(float tileSize = 32f)
    {
        TileObstacleGrid grid = new(Size, Size, tileSize);
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                if (_tiles[(y * Size) + x].IsSolid)
                {
                    grid.SetSolid(x, y, true);
                }
            }
        }

        for (int i = 0; i < _props.Count; i++)
        {
            MapProp p = _props[i];
            if (p.HasCollision)
            {
                int px = Math.Clamp(p.LocalTileX, 0, Size - 1);
                int py = Math.Clamp(p.LocalTileY, 0, Size - 1);
                grid.SetSolid(px, py, true);
            }
        }

        return grid;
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
