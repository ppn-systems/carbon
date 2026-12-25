// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;

namespace Carbon.Desktop.Rendering.World.Terrain.Shores;

/// <summary>
/// Collects where the foam breaks on one tile: along the edges a water tile lies across, or the cuts of a land tile; on
/// rock, at the stones in the water. A tile shares <see cref="RectsPerTile"/> among its spots.
/// </summary>
internal static class ShoreFoamSpots
{
    /// <summary>The most rectangles one tile's foam draws in a frame.</summary>
    public const int RectsPerTile = 8;

    private const int MostSpots = 4;
    private const int FacePixels = 4;

    /// <summary>Adds the spots of the tile (<paramref name="lx"/>, <paramref name="ly"/>); returns whether it has a shore.</summary>
    public static bool Collect(
        List<ChunkTerrainRenderer.RippleSpot> spots, ShoreEdges edges, int lx, int ly, Vector2 centre, int seed, bool deep)
    {
        Span<ShoreFoamSpot> found = stackalloc ShoreFoamSpot[MostSpots];
        int count = 0;
        bool shore = false;
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                foreach (ref readonly ShoreEdgeRecord record in edges.Of(lx + dx, ly + dy, out _))
                {
                    bool here = record.IsAcross(lx, ly) || (record.IsCut && record.LandX == lx && record.LandY == ly);
                    if (!here)
                    {
                        continue;
                    }

                    shore = true;
                    if (count < MostSpots && TryBreakOn(in record, out ShoreFoamSpot spot))
                    {
                        found[count++] = spot;
                    }
                }
            }
        }

        for (int i = 0; i < count; i++)
        {
            spots.Add(new ChunkTerrainRenderer.RippleSpot(centre, seed + i, deep)
            {
                Shore = found[i] with { Rects = RectsPerTile / count },
            });
        }

        return shore;
    }

    private static bool TryBreakOn(in ShoreEdgeRecord record, out ShoreFoamSpot spot)
    {
        ShoreFoam foam = record.Style.Foam;
        // An earth face stands in the water, and the foam breaks at its foot.
        int face = foam == ShoreFoam.Thin && record.Edge.ShowsItsFace ? FacePixels : 0;
        spot = new ShoreFoamSpot(record.Edge, record.Corners, foam, 0, (int)record.Edge.Pixels, face, 0);
        if (foam != ShoreFoam.Stones)
        {
            return foam != ShoreFoam.None;
        }

        Span<ShoreStone> stones = stackalloc ShoreStone[ShoreStones.Most];
        GroundEdge edge = record.Edge;
        int count = ShoreStones.Layout(in edge, record.Seed, stones);
        if (count == 0)
        {
            return false;
        }

        // The wash breaks before the group, at the foot of its first stone as the screen shows it.
        ShoreStone first = stones[0];
        ShoreStone last = stones[count - 1];
        float down = edge.ToLand.Y;
        int foot = down > 0.1f ? -first.Height - 1 : down < -0.1f ? first.Height - 1 : 0;
        spot = spot with { Along = Math.Max(0, first.Along - 1), Length = last.Along + last.Width - first.Along + 2, Out = first.Out + foot };
        return true;
    }
}
