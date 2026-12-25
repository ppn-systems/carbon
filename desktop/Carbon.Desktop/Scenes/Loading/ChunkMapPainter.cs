// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Scenes.Loading;

/// <summary>
/// The chunk colormap of a world that is starting: a square grid whose cells appear from the middle outwards and change
/// colour as the progress grows, in an order the world's seed decides.
/// </summary>
internal sealed class ChunkMapPainter
{
    private const int GridDimension = 21;
    private const float CellSize = 10f;

    /// <summary>The side of the square.</summary>
    public const float Size = GridDimension * CellSize;

    private static readonly ColorRgba s_stageEmpty = new(0, 0, 0, 255);
    private static readonly ColorRgba s_stageSeed = new(44, 48, 58, 255);
    private static readonly ColorRgba s_stageStructure = new(96, 102, 116, 255);
    private static readonly ColorRgba s_stageBiome = new(58, 118, 158, 255);
    private static readonly ColorRgba s_stageSurfaceA = new(98, 166, 84, 255);
    private static readonly ColorRgba s_stageSurfaceB = new(182, 154, 80, 255);
    private static readonly ColorRgba s_stageLightA = new(126, 212, 206, 255);
    private static readonly ColorRgba s_stageLightB = new(236, 198, 98, 255);
    private static readonly ColorRgba s_stageFull = new(244, 246, 250, 255);

    private readonly float[] _thresholds = new float[GridDimension * GridDimension];
    private readonly byte[] _variants = new byte[GridDimension * GridDimension];

    public ChunkMapPainter(ulong seed)
    {
        int center = GridDimension / 2;
        float maxDist = MathF.Sqrt(2f * center * center);
        for (int cy = 0; cy < GridDimension; cy++)
        {
            int dy = cy - center;
            int rowOffset = cy * GridDimension;
            for (int cx = 0; cx < GridDimension; cx++)
            {
                int dx = cx - center;
                float normDist = MathF.Sqrt((dx * dx) + (dy * dy)) / maxDist;
                ulong hash = HashCell(seed, cx, cy);
                float jitter = (((hash & 0xFFUL) / 255f) - 0.5f) * 0.12f;
                int idx = rowOffset + cx;
                _thresholds[idx] = Math.Clamp(0.02f + (normDist * 0.78f) + jitter, 0.01f, 0.82f);
                _variants[idx] = (byte)((hash >> 8) & 3UL);
            }
        }
    }

    /// <summary>Draws the square of <paramref name="progress"/> in <paramref name="area"/>.</summary>
    public void Paint(GeometryBatch geometry, in RectangleF area, float progress)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        geometry.FillRectangle(in area, s_stageEmpty);
        this.PaintCells(geometry, in area, progress);
    }

    // Neighbouring cells of one colour in a row are one quad.
    private void PaintCells(GeometryBatch geometry, in RectangleF gridRect, float progress)
    {
        for (int cy = 0; cy < GridDimension; cy++)
        {
            float cellY = gridRect.Y + (cy * CellSize);
            int rowOffset = cy * GridDimension;
            int runStart = -1;
            ColorRgba runColor = default;

            for (int cx = 0; cx < GridDimension; cx++)
            {
                int idx = rowOffset + cx;
                float delta = progress - _thresholds[idx];
                if (delta < 0f)
                {
                    if (runStart >= 0)
                    {
                        geometry.FillRectangle(new RectangleF(gridRect.X + (runStart * CellSize), cellY, (cx - runStart) * CellSize, CellSize), runColor);
                        runStart = -1;
                    }

                    continue;
                }

                ColorRgba cellColor = ResolveStageColor(delta, _variants[idx]);
                if (runStart < 0)
                {
                    runStart = cx;
                    runColor = cellColor;
                }
                else if (cellColor != runColor)
                {
                    geometry.FillRectangle(new RectangleF(gridRect.X + (runStart * CellSize), cellY, (cx - runStart) * CellSize, CellSize), runColor);
                    runStart = cx;
                    runColor = cellColor;
                }
            }

            if (runStart >= 0)
            {
                geometry.FillRectangle(new RectangleF(gridRect.X + (runStart * CellSize), cellY, (GridDimension - runStart) * CellSize, CellSize), runColor);
            }
        }
    }

    private static ulong HashCell(ulong seed, int cx, int cy)
    {
        ulong x = seed ^ ((uint)cx * 0x9E3779B97F4A7C15UL) ^ ((uint)cy * 0xBF58476D1CE4E5B9UL);
        x ^= x >> 30;
        x *= 0xBF58476D1CE4E5B9UL;
        x ^= x >> 27;
        x *= 0x94D049BB133111EBUL;
        x ^= x >> 31;
        return x;
    }

    private static ColorRgba ResolveStageColor(float delta, byte variant)
    {
        if (delta >= 0.160f)
        {
            return s_stageFull;
        }

        if (delta >= 0.125f)
        {
            return (variant & 1) == 0 ? s_stageLightA : s_stageLightB;
        }

        if (delta >= 0.090f)
        {
            return variant < 2 ? s_stageSurfaceA : s_stageSurfaceB;
        }

        if (delta >= 0.055f)
        {
            return s_stageBiome;
        }

        return delta >= 0.025f ? s_stageStructure : s_stageSeed;
    }
}
