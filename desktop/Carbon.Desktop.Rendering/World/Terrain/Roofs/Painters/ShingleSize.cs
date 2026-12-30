// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs.Painters;

/// <summary>The height of a shingle row and the width of a shingle: the smallest ones a roof's quad budget pays for.</summary>
internal readonly record struct ShingleSize(float Row, float Width)
{
    /// <summary>UI: height of one shingle row in world pixels (larger on very deep roofs).</summary>
    internal const float RowHeight = 6f;

    /// <summary>UI: width of one shingle in world pixels.</summary>
    internal const float ShingleWidth = 8f;

    private const float DrawnShare = 0.66f; // joints and highlights per shingle, rounded up for the budget

    /// <summary>Fits a roof of <paramref name="area"/> square pixels and <paramref name="height"/> rows of pixels.</summary>
    public static ShingleSize Fit(float area, float height, int budget, bool joints, int linesPerRow)
    {
        float scale = 1f;
        while (scale < 6f)
        {
            float row = MathF.Ceiling(RowHeight * scale);
            float shingle = MathF.Ceiling(ShingleWidth * scale);
            float cost = (linesPerRow * height / row) + (joints ? DrawnShare * area / (row * shingle) : 0f);
            if (cost <= budget)
            {
                break;
            }

            scale *= 1.1f;
        }

        return new ShingleSize(MathF.Ceiling(RowHeight * scale), MathF.Ceiling(ShingleWidth * scale));
    }
}
