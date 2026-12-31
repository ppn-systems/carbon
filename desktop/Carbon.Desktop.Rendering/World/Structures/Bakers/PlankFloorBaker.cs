// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Common;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Structures.Bakers;

/// <summary>Bakes wooden floors and plank decks.</summary>
internal static class PlankFloorBaker
{
    /// <summary>Bakes four planks with their joints and nails, and a trim where the floor ends.</summary>
    public static void Bake(in StructureSurface t, in TileCell cell, bool isDeck)
    {
        (float x, float y, float s, float u) = (cell.X, cell.Y, cell.Size, cell.Unit);
        (bool hasN, bool hasE, bool hasS, bool hasW) = (cell.HasNorth, cell.HasEast, cell.HasSouth, cell.HasWest);
        ColorRgba baseA = isDeck ? new ColorRgba(142, 108, 70, 255) : new ColorRgba(162, 126, 88, 255);
        ColorRgba baseB = isDeck ? new ColorRgba(126, 94, 60, 255) : new ColorRgba(148, 114, 78, 255);
        ColorRgba seam = isDeck ? new ColorRgba(34, 42, 36, 175) : new ColorRgba(58, 38, 22, 95);
        ColorRgba trim = isDeck ? new ColorRgba(92, 66, 40, 255) : new ColorRgba(112, 82, 52, 255);
        ColorRgba hi = new(255, 240, 215, 42);
        ColorRgba nail = new(65, 46, 28, 170);

        float plankH = s * 0.25f;
        for (int row = 0; row < 4; row++)
        {
            uint rowHash = TileVariation.TileHash((cell.TileX * 5) + row, (cell.TileY * 7) + row);
            ColorRgba rowCol = TileVariation.VaryColor((row & 1) == 0 ? baseA : baseB, rowHash, 9);
            float py = y + (row * plankH);
            t.Rect(x, py, s, plankH, rowCol);
            t.Rect(x, py, s, 0.9f * u, hi);
            t.Rect(x, py + plankH - (1.0f * u), s, 1.0f * u, seam);

            // Deterministic staggered butt-joint per row so planks continue organically across tile borders
            if (((cell.TileX + row) & 1) == 0 || isDeck)
            {
                float jointX = (4f + ((rowHash >> 5) % 24U)) * u;
                t.Rect(x + jointX, py, 1.0f * u, plankH, seam);
                t.Rect(x + MathF.Max(2f * u, jointX - (2.5f * u)), py + (plankH * 0.45f), 1.4f * u, 1.4f * u, nail);
            }
        }

        // Perimeter border trim only where floor meets open ground/water
        float edge = 2.2f * u;
        if (!hasN)
        {
            t.Rect(x, y, s, edge, trim);
            t.Rect(x, y, s, 1.1f * u, hi);
        }

        if (!hasS)
        {
            t.Rect(x, y + s - edge, s, edge, trim);
        }

        if (!hasW)
        {
            t.Rect(x, y, edge, s, trim);
        }

        if (!hasE)
        {
            t.Rect(x + s - edge, y, edge, s, trim);
        }

        if (isDeck && (!hasN || !hasS || !hasW || !hasE))
        {
            if (!hasN && !hasW)
            {
                t.Rect(x, y, 3.5f * u, 3.5f * u, seam);
            }

            if (!hasN && !hasE)
            {
                t.Rect(x + s - (3.5f * u), y, 3.5f * u, 3.5f * u, seam);
            }
        }
    }
}
