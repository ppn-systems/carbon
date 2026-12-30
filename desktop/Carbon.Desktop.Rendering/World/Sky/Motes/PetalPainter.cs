// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.World.Sky.Clouds;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Sky.Motes;

/// <summary>Petals over the meadows and the blossom woods: cells that turn over while they fall.</summary>
internal sealed class PetalPainter(SkyAtlas atlas)
{
    private const float FallPerSecond = 11f;

    private static readonly ColorRgba s_petal = new(0xF9, 0xA8, 0xD4, 0xEC);
    private static readonly ColorRgba s_pale = new(0xFD, 0xE8, 0xF5, 0xF0);
    private static readonly ColorRgba s_under = new(0xD0, 0x72, 0xA8, 0xE0);

    public void Paint(ICellCanvas canvas, ChunkWorld2D world, in SkyView view, float drift)
    {
        if (view.Low)
        {
            return;
        }

        (int firstX, int lastX) = CloudPlacement.Grid(view.Bounds.X, view.Bounds.X + view.Bounds.Width, 0f, PetalDrift.Cell, 0f);
        (int firstY, int lastY) = CloudPlacement.Grid(view.Bounds.Y, view.Bounds.Y + view.Bounds.Height, 0f, PetalDrift.Cell, 0f);
        for (int cy = firstY; cy <= lastY; cy++)
        {
            for (int cx = firstX; cx <= lastX; cx++)
            {
                uint h = SkyHash.Cell(cx, cy, 0x9E3779B9u);
                if ((h & 1u) != 0u)
                {
                    continue;
                }

                float x = (cx * PetalDrift.Cell) + ((drift + (h & 0xFFu)) % PetalDrift.Cell);
                float y = (cy * PetalDrift.Cell) + (((view.Time * FallPerSecond) + ((h >> 8) & 0xFFu)) % PetalDrift.Cell);
                BiomeKind biome = atlas.BiomeAt(world, (int)MathF.Floor(x / view.TileSize), (int)MathF.Floor(y / view.TileSize));
                if (biome is BiomeKind.BlossomWoods or BiomeKind.LushPlains)
                {
                    float phase = (view.Time * 3.8f) + cx + cy;
                    int left = view.CellOf(x + (MathF.Sin(phase) * 4.5f));
                    Turn(canvas, left, view.CellOf(y), (int)(phase * 1.1f) & 3, (h & 2u) == 0u ? s_petal : s_pale);
                }
            }
        }
    }

    // Flat, tipped, on edge, tipped the other way.
    private static void Turn(ICellCanvas canvas, int x, int y, int pose, ColorRgba face)
    {
        switch (pose)
        {
            case 0:
                canvas.Fill(x, y, 3, 1, face);
                canvas.Fill(x + 1, y + 1, 2, 1, s_under);
                break;
            case 1:
                canvas.Fill(x, y, 2, 1, face);
                canvas.Fill(x + 1, y + 1, 2, 1, face);
                break;
            case 2:
                canvas.Fill(x + 1, y, 1, 2, s_under);
                break;
            default:
                canvas.Fill(x + 1, y, 2, 1, face);
                canvas.Fill(x, y + 1, 2, 1, face);
                break;
        }
    }
}
