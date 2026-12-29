// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using Carbon.Maps.Props;

namespace Carbon.Maps.Data;

/// <summary>
/// The props of one chunk and the index over them: which prop stands on a tile, which tiles are taken and where the colliding
/// ones stand. It reads as a list; it is changed only by its own methods, which keep the index. Edits expect the chunk lock,
/// reads take none: a mask is never seen emptied while it is built again.
/// </summary>
public sealed class ChunkProps : IReadOnlyList<MapProp>
{
    private const int MaskWords = Chunk2D.Size * Chunk2D.Size / 64;

    private readonly List<MapProp> _props = new();

    // The collision circle of each colliding prop, in prop order, for the collision and raycast loops.
    private readonly List<PropCircle> _solidCircles = new();

    // One bit per tile: set when at least one colliding prop occupies the tile (O(1) walkability lookups).
    private readonly ulong[] _solidMask = new ulong[MaskWords];

    // One bit per tile: set when any active (non-destroyed) prop occupies the tile, including non-solid forage/flora.
    private readonly ulong[] _activeMask = new ulong[MaskWords];

    // O(1) lookup from local tile index to the first prop index in _props (-1 when empty).
    private readonly short[] _indexByTile = new short[Chunk2D.Size * Chunk2D.Size];

    // The props as the seed made them, kept once an edit changes a sealed chunk; until then _props still is them.
    private List<MapProp>? _made;
    private bool _sealed;
    private bool _edited;

    internal ChunkProps() => Array.Fill(_indexByTile, (short)-1);

    /// <inheritdoc/>
    public int Count => _props.Count;

    /// <summary>Gets the collision circle of each prop with <see cref="MapProp.HasCollision"/>, in prop order.</summary>
    internal ReadOnlySpan<PropCircle> SolidCircles => CollectionsMarshal.AsSpan(_solidCircles);

    /// <inheritdoc/>
    public MapProp this[int index] => _props[index];

    /// <summary>Enumerates the props without allocating.</summary>
    public List<MapProp>.Enumerator GetEnumerator() => _props.GetEnumerator();

    IEnumerator<MapProp> IEnumerable<MapProp>.GetEnumerator() => _props.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => _props.GetEnumerator();

    /// <summary>Appends a prop.</summary>
    /// <param name="prop">The prop to add.</param>
    public void Add(in MapProp prop)
    {
        this.KeepAsMade();
        _props.Add(prop);
        this.Index(_props.Count - 1, prop, _solidMask, _activeMask);
    }

    /// <summary>Replaces the prop at <paramref name="index"/> (e.g. after damage).</summary>
    /// <param name="index">Index of the prop.</param>
    /// <param name="prop">The updated prop.</param>
    public void Set(int index, in MapProp prop)
    {
        this.KeepAsMade();
        _props[index] = prop;
        this.Reindex();
    }

    /// <summary>Removes the props matching a predicate.</summary>
    /// <param name="match">Returns <c>true</c> for props to remove.</param>
    /// <returns>The number of props removed.</returns>
    public int RemoveAll(Predicate<MapProp> match)
    {
        this.KeepAsMade();
        int removed = _props.RemoveAll(match);
        if (removed > 0)
        {
            this.Reindex();
        }

        return removed;
    }

    /// <summary>Finds the index of the first prop anchored on the given local tile.</summary>
    /// <param name="localX">Local tile X.</param>
    /// <param name="localY">Local tile Y.</param>
    /// <returns>The prop index, or -1 when the tile has no prop.</returns>
    public int FindIndexAt(int localX, int localY) =>
        (uint)localX < Chunk2D.Size && (uint)localY < Chunk2D.Size
            ? _indexByTile[(localY * Chunk2D.Size) + localX]
            : -1;

    /// <summary>Returns whether a colliding prop occupies the given local tile. O(1), allocation-free.</summary>
    /// <param name="localX">Local tile X.</param>
    /// <param name="localY">Local tile Y.</param>
    /// <returns><c>true</c> when a solid, non-destroyed prop is anchored on the tile.</returns>
    public bool HasSolidAt(int localX, int localY) => IsSet(_solidMask, localX, localY);

    /// <summary>
    /// Returns whether any active (non-destroyed) prop—solid or non-solid—occupies the given local tile. O(1), allocation-free.
    /// </summary>
    /// <param name="localX">Local tile X.</param>
    /// <param name="localY">Local tile Y.</param>
    /// <returns><c>true</c> when a non-destroyed prop is anchored on the tile.</returns>
    public bool HasActiveAt(int localX, int localY) => IsSet(_activeMask, localX, localY);

    /// <summary>Removes every prop, for a chunk that is reused; no reader holds it then.</summary>
    internal void Reset()
    {
        _props.Clear();
        _solidCircles.Clear();
        Array.Clear(_solidMask);
        Array.Clear(_activeMask);
        Array.Fill(_indexByTile, (short)-1);
        _made?.Clear();
        _sealed = false;
        _edited = false;
    }

    // What stands now is what the seed made: an edit from here on leaves a copy of it behind.
    internal void Seal() => _sealed = true;

    // Takes the props the source was made with, without its edits; no reader holds this chunk yet.
    internal void CopyMadeFrom(ChunkProps source)
    {
        this.Reset();
        List<MapProp> made = source._edited ? source._made! : source._props;
        for (int i = 0; i < made.Count; i++)
        {
            this.Add(made[i]);
        }
    }

    private void KeepAsMade()
    {
        if (_sealed && !_edited)
        {
            (_made ??= new List<MapProp>(_props.Count)).AddRange(_props);
            _edited = true;
        }
    }

    private static bool IsSet(ulong[] mask, int localX, int localY)
    {
        if ((uint)localX >= Chunk2D.Size || (uint)localY >= Chunk2D.Size)
        {
            return false;
        }

        int bit = (localY * Chunk2D.Size) + localX;
        return (mask[bit >> 6] & (1UL << (bit & 63))) != 0;
    }

    // What one prop adds to the index. A prop outside the chunk marks the nearest tile and is found on none.
    private void Index(int index, in MapProp prop, Span<ulong> solidMask, Span<ulong> activeMask)
    {
        if ((uint)prop.LocalTileX < Chunk2D.Size && (uint)prop.LocalTileY < Chunk2D.Size)
        {
            int tile = (prop.LocalTileY * Chunk2D.Size) + prop.LocalTileX;
            if (_indexByTile[tile] < 0)
            {
                _indexByTile[tile] = (short)index;
            }
        }

        if (prop.Destructibility.IsDestroyed)
        {
            return;
        }

        int bit = (Math.Clamp(prop.LocalTileY, 0, Chunk2D.Size - 1) * Chunk2D.Size) + Math.Clamp(prop.LocalTileX, 0, Chunk2D.Size - 1);
        ulong flag = 1UL << (bit & 63);
        activeMask[bit >> 6] |= flag;
        if (prop.HasCollision)
        {
            _solidCircles.Add(new PropCircle(prop.CollisionCenter, prop.CollisionRadius));
            solidMask[bit >> 6] |= flag;
        }
    }

    private void Reindex()
    {
        _solidCircles.Clear();
        Array.Fill(_indexByTile, (short)-1);
        Span<ulong> solidMask = stackalloc ulong[MaskWords];
        Span<ulong> activeMask = stackalloc ulong[MaskWords];
        for (int i = 0; i < _props.Count; i++)
        {
            this.Index(i, _props[i], solidMask, activeMask);
        }

        for (int i = 0; i < MaskWords; i++)
        {
            Volatile.Write(ref _solidMask[i], solidMask[i]);
            Volatile.Write(ref _activeMask[i], activeMask[i]);
        }
    }
}
