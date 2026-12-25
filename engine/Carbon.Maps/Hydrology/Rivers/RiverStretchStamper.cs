// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Primitives.Hashing;

namespace Carbon.Maps.Hydrology.Rivers;

/// <summary>
/// Stamps one stretch of river onto a region's tiles in a single pass over its bounding box: each tile is measured against
/// the nearest piece of the curve (one box, not one per piece, which overlapped about sixfold).
/// </summary>
internal sealed class RiverStretchStamper
{
    private readonly ulong _seed;

    public RiverStretchStamper(ulong seed) => _seed = seed;

    /// <summary>Stamps the curve, its half-width running linearly from <paramref name="ha"/> to <paramref name="hb"/>.</summary>
    public void Stamp(in WaterField field, in RiverCurve curve, float ha, float hb)
    {
        float maxHalf = MathF.Max(ha, hb);
        float reach = maxHalf + ((WaterField.MaxStampedDistance - WorldConstants.RiverChannel) * RiverShape.BankScale(maxHalf));
        TileBox box = curve.ClipTo(in field, reach);
        if (box.IsEmpty)
        {
            return;
        }

        float reachSq = reach * reach;

        // Each row only needs the span the curve's reach covers there.
        float cover = curve.CoverRadius(reach);
        float coverSq = cover * cover;
        for (int ty = box.MinY; ty <= box.MaxY; ty++)
        {
            int worldY = field.OriginY + ty;
            float py = worldY + 0.5f;
            int row = ty * RiverNetwork.RegionSize;
            (float spanLo, float spanHi) = curve.RowSpan(py, coverSq);
            int rowMinX = Math.Max(box.MinX, (int)MathF.Floor(spanLo) - field.OriginX);
            int rowMaxX = Math.Min(box.MaxX, (int)MathF.Ceiling(spanHi) - field.OriginX);
            for (int tx = rowMinX; tx <= rowMaxX; tx++)
            {
                int worldX = field.OriginX + tx;
                float px = worldX + 0.5f;
                float bestSq = curve.NearestSquared(px, py, out float along);
                if (bestSq >= reachSq)
                {
                    continue;
                }

                float dist = MathF.Sqrt(bestSq);
                float half = ha + ((hb - ha) * along);
                int index = row + tx;
                if (dist > half)
                {
                    field.StoreDistance(index, WorldConstants.RiverChannel + ((dist - half) / RiverShape.BankScale(half)));
                    continue;
                }

                float across = dist / half;
                field.StoreDistance(index, WorldConstants.RiverChannel * across);
                field.StoreDepth(index, this.BedDepth(half, across, worldX, worldY));
            }
        }
    }

    // A parabolic bed, as deep as the channel is wide (one tile less, for the tiles the edge rounds off): zero at the
    // banks, deepest mid-stream.
    private float BedDepth(float half, float across, int worldX, int worldY)
    {
        float depth = WaterDepth.MaxDepthForChannelWidth((2f * half) - 1f) * (1f - (across * across));

        // Natural fords break up big rivers into wadeable crossings every ~8 coarse zones.
        return depth >= WaterDepth.MediumFrom && (SpatialHash.Hash32(_seed, worldX >> 4, worldY >> 4, 0xF08DUL) & 7) == 0
            ? WaterDepth.MediumFrom * 0.9f
            : depth;
    }
}
