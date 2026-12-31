// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Carbon.Desktop.Rendering.World.Terrain.Baking;
using Carbon.Desktop.Rendering.World.Terrain.Shores;
using Carbon.Desktop.VectorArt;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;

namespace Carbon.Desktop.Rendering.World.Terrain.Seams;

/// <summary>
/// The seams of one chunk and a tile around it: each tile's east and south side, with its line worked out once.
/// </summary>
internal sealed class SeamEdges
{
    private const int Border = 1;
    private const int Stride = Chunk2D.Size + (2 * Border);

    private readonly List<SeamEdge> _edges = new();
    private readonly List<sbyte> _lines = new();
    private readonly (int Start, int Count)[] _tiles = new (int, int)[Stride * Stride];

    /// <summary>Finds the seams of the chunk whose north west tile is (<paramref name="baseX"/>, <paramref name="baseY"/>).</summary>
    public void Find(ChunkGroundSampler ground, int baseX, int baseY, float size, IVectorArtLibrary? art)
    {
        _edges.Clear();
        _lines.Clear();
        for (int ly = -Border; ly < Chunk2D.Size + Border; ly++)
        {
            for (int lx = -Border; lx < Chunk2D.Size + Border; lx++)
            {
                int start = _edges.Count;
                this.TryAdd(ground, lx, ly, upright: true, baseX, baseY, size, art);
                this.TryAdd(ground, lx, ly, upright: false, baseX, baseY, size, art);
                _tiles[((ly + Border) * Stride) + lx + Border] = (start, _edges.Count - start);
            }
        }
    }

    /// <summary>Gets the seams on the east and south side of a tile, and the index of the first.</summary>
    public ReadOnlySpan<SeamEdge> Of(int lx, int ly, out int first)
    {
        (int start, int count) = lx is >= -Border and < Chunk2D.Size + Border && ly is >= -Border and < Chunk2D.Size + Border
            ? _tiles[((ly + Border) * Stride) + lx + Border]
            : (0, 0);
        first = start;
        return CollectionsMarshal.AsSpan(_edges).Slice(start, count);
    }

    /// <summary>Gets the line of a seam, from its <see cref="GroundEdge.FirstColumn"/>.</summary>
    public ReadOnlySpan<sbyte> Line(int index) =>
        CollectionsMarshal.AsSpan(_lines).Slice(index * GroundEdge.Columns, GroundEdge.Columns);

    // Whether the side along is the same seam: the same two biomes, the same way round.
    private static bool RunsOn(
        ChunkGroundSampler ground, int x, int y, int ox, int oy, bool firstWins, BiomeKind strong, BiomeKind weak)
    {
        ref readonly MapTile first = ref ground.Tile(x, y);
        ref readonly MapTile second = ref ground.Tile(ox, oy);
        return SeamStrength.Meet(in first, in second) && (firstWins ? first : second).Biome == strong &&
            (firstWins ? second : first).Biome == weak;
    }

    private static bool IsSeam(ChunkGroundSampler ground, int lx, int ly, bool upright) => SeamStrength.Meet(
        in ground.Tile(lx, ly), in ground.Tile(upright ? lx + 1 : lx, upright ? ly : ly + 1));

    // Whether the side along would carry a cluster by its place alone.
    private static bool IsSpaced(int lx, int ly, bool upright, int baseX, int baseY)
    {
        int along = upright ? baseY + ly : baseX + lx;
        return ((along % SeamPatches.Spacing) + SeamPatches.Spacing) % SeamPatches.Spacing == 0;
    }

    // A side gives way to one that stands less than a bare tile off: of two alike to the one west or north of it, and a
    // lying side to an upright one. All of it is read from the tiles, so every chunk says the same.
    private static bool HasCluster(ChunkGroundSampler ground, int lx, int ly, bool upright, int baseX, int baseY)
    {
        if (!IsSpaced(lx, ly, upright, baseX, baseY))
        {
            return false;
        }

        for (int back = 1; back <= 2; back++)
        {
            if (IsSeam(ground, upright ? lx - back : lx, upright ? ly : ly - back, upright))
            {
                return false;
            }
        }

        if (upright)
        {
            return true;
        }

        for (int j = ly - 1; j <= ly + 2; j++)
        {
            for (int i = lx - 2; i <= lx + 1; i++)
            {
                if (IsSpaced(i, j, upright: true, baseX, baseY) && IsSeam(ground, i, j, upright: true))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private void TryAdd(ChunkGroundSampler ground, int lx, int ly, bool upright, int baseX, int baseY, float size, IVectorArtLibrary? art)
    {
        int ox = upright ? lx + 1 : lx;
        int oy = upright ? ly : ly + 1;
        ref readonly MapTile first = ref ground.Tile(lx, ly);
        ref readonly MapTile second = ref ground.Tile(ox, oy);
        if (!SeamStrength.Meet(in first, in second))
        {
            return;
        }

        bool firstWins = SeamStrength.Of(first.Biome) > SeamStrength.Of(second.Biome);
        ref readonly MapTile strong = ref firstWins ? ref first : ref second;
        ref readonly MapTile weak = ref firstWins ? ref second : ref first;

        // The side runs from (ox, oy), north to south or west to east.
        int endX = upright ? ox : ox + 1;
        int endY = upright ? oy + 1 : oy;
        float from = (upright ? baseY + oy : baseX + ox) * size;
        float perp = (upright ? baseX + ox : baseY + oy) * size;
        int ax = upright ? 0 : 1;
        int ay = upright ? 1 : 0;
        GroundEdge edge = new(from, from + size, perp, perp, firstWins ? 1 : -1, upright)
        {
            RunsOnFrom = RunsOn(ground, lx - ax, ly - ay, ox - ax, oy - ay, firstWins, strong.Biome, weak.Biome),
            RunsOnTo = RunsOn(ground, lx + ax, ly + ay, ox + ax, oy + ay, firstWins, strong.Biome, weak.Biome),
        };
        _edges.Add(new SeamEdge(
            edge, strong.Biome, weak.Biome,
            new ColorPair(ground.CornerColor(ox, oy, in strong, art), ground.CornerColor(endX, endY, in strong, art)),
            new ColorPair(ground.CornerColor(ox, oy, in weak, art), ground.CornerColor(endX, endY, in weak, art)),
            upright ? baseY + ly : baseX + lx,
            TerrainSurface.Hash(baseX + ox, baseY + oy, upright ? 0x5EB1u : 0x5EB2u),
            strong.HeightLevel,
            HasCluster(ground, lx, ly, upright, baseX, baseY)));
        int firstColumn = _lines.Count;
        CollectionsMarshal.SetCount(_lines, firstColumn + GroundEdge.Columns);
        Span<sbyte> line = CollectionsMarshal.AsSpan(_lines)[firstColumn..];
        line.Clear();

        // A seam's line rounds off within its own depth of an end.
        (int firstRead, int lastRead) = edge.LineColumns(SeamLine.Bound + 1);
        for (int i = firstRead; i < lastRead; i++)
        {
            line[i] = (sbyte)SeamLine.At(in edge, edge.FirstColumn + i);
        }
    }
}
