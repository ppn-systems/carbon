// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;

namespace Carbon.Desktop.Rendering.World.Terrain.Shores;

/// <summary>
/// Where the small things of one edge go: places along it and into the water or the land from its line, on the art pixel
/// grid, and the strips beside a piece of it.
/// </summary>
internal readonly ref struct ShoreBrush
{
    private readonly GroundEdge _edge;
    private readonly ReadOnlySpan<sbyte> _line;
    private readonly ChunkMeshBuilder _builder;
    private readonly CellRect _cell;

    public ShoreBrush(ChunkMeshBuilder builder, in CellRect cell, in GroundEdge edge, ReadOnlySpan<sbyte> line)
    {
        _builder = builder;
        _cell = cell;
        _edge = edge;
        _line = line;
    }

    /// <summary>
    /// Gets the point <paramref name="along"/> art pixels along the edge and <paramref name="out"/> art pixels from the
    /// line into the water (negative: into the land).
    /// </summary>
    public Vector2 At(float along, float @out)
    {
        float position = _edge.From + (along * ArtPixels.Size);
        int column = Math.Clamp(ArtPixels.At(position) - _edge.FirstColumn, 0, _line.Length - 1);
        Vector2 point = _edge.PointAt(position) + (_edge.ToLand * ((_line[column] - @out) * ArtPixels.Size));
        return new Vector2(ArtPixels.Snap(point.X), ArtPixels.Snap(point.Y));
    }

    /// <summary>Fills art pixels from a point of <see cref="At"/>, cut at the cell.</summary>
    public void Fill(Vector2 at, int x, int y, int width, int height, ColorRgba color, float mark = 0f) => _cell.Fill(
        _builder, at.X + (x * ArtPixels.Size), at.Y + (y * ArtPixels.Size), width * ArtPixels.Size, height * ArtPixels.Size, color, mark);

    /// <summary>
    /// Paints a strip of <paramref name="reach"/> art pixels from the line beside a piece of the edge: into the land
    /// (<paramref name="sign"/> +1) or into the water (-1).
    /// </summary>
    public void Strip(float along, float length, int sign, int reach, ColorRgba color, float mark = 0f)
    {
        GroundEdge part = _edge.Part(along, length);
        int skip = part.FirstColumn - _edge.FirstColumn;
        EdgeStrip.Paint(_builder, in _cell, in part, _line[skip..], new Strip(
            StripKind.Band, sign, reach, reach, 0u, 0, false, new ColorPair(color, color), mark));
    }
}
