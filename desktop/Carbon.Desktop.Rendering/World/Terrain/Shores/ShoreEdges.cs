// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Carbon.Maps.Data;

namespace Carbon.Desktop.Rendering.World.Terrain.Shores;

/// <summary>
/// The edges of one chunk's coast, grouped by their land tile (the chunk and a tile around it), each with its line worked
/// out once. Reused bake after bake.
/// </summary>
internal sealed class ShoreEdges
{
    private const int Border = 1;
    private const int Stride = Chunk2D.Size + (2 * Border);

    private readonly List<ShoreEdgeRecord> _records = new();
    private readonly List<sbyte> _lines = new();
    private readonly (int Start, int Count)[] _tiles = new (int, int)[Stride * Stride];

    /// <summary>Forgets the last chunk.</summary>
    public void Clear()
    {
        _records.Clear();
        _lines.Clear();
        Array.Clear(_tiles);
    }

    /// <summary>Adds an edge of the tile (<paramref name="record"/>'s land tile); the edges of one tile are added together.</summary>
    public void Add(in ShoreEdgeRecord record)
    {
        ref (int Start, int Count) slot = ref _tiles[((record.LandY + Border) * Stride) + record.LandX + Border];
        if (slot.Count == 0)
        {
            slot.Start = _records.Count;
        }

        slot.Count++;
        _records.Add(record);
        GroundEdge edge = record.Edge;
        int first = _lines.Count;
        CollectionsMarshal.SetCount(_lines, first + GroundEdge.Columns);
        Span<sbyte> line = CollectionsMarshal.AsSpan(_lines)[first..];
        line.Clear();
        (int start, int end) = edge.LineColumns(GroundEdge.Cap);
        for (int i = start; i < end; i++)
        {
            line[i] = (sbyte)ShoreLine.At(in edge, edge.FirstColumn + i, record.Corners);
        }
    }

    /// <summary>Gets the edges whose land is one tile, and the index of the first.</summary>
    public ReadOnlySpan<ShoreEdgeRecord> Of(int lx, int ly, out int first)
    {
        (int start, int count) = lx is >= -Border and < Chunk2D.Size + Border && ly is >= -Border and < Chunk2D.Size + Border
            ? _tiles[((ly + Border) * Stride) + lx + Border]
            : (0, 0);
        first = start;
        return CollectionsMarshal.AsSpan(_records).Slice(start, count);
    }

    /// <summary>Gets one edge.</summary>
    public ref readonly ShoreEdgeRecord Record(int index) => ref CollectionsMarshal.AsSpan(_records)[index];

    /// <summary>Gets the line of an edge, from its <see cref="GroundEdge.FirstColumn"/>.</summary>
    public ReadOnlySpan<sbyte> Line(int index) =>
        CollectionsMarshal.AsSpan(_lines).Slice(index * GroundEdge.Columns, GroundEdge.Columns);
}
