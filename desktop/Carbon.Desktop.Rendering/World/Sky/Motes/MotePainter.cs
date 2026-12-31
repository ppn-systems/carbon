// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.World.Sky.Clouds;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Sky.Motes;

/// <summary>Sun motes over the gardens by day, fireflies with their small lights by night.</summary>
internal sealed class MotePainter(SkyAtlas atlas)
{
    private const int Grid = 160;
    private const int MostLights = 6;

    private static readonly ColorRgba s_mote = new(0xFE, 0xF0, 0xB2, 0x96);
    private static readonly ColorRgba s_fireflyCore = new(0xFD, 0xF6, 0xA8);
    private static readonly ColorRgba s_fireflyHalo = new(0xFA, 0xCC, 0x15, 0x60);
    private static readonly ColorRgba s_fireflyAsleep = new(0x4A, 0x46, 0x20);

    public void Paint(ICellCanvas canvas, ChunkWorld2D world, List<PointLight> lights, in SkyView view)
    {
        ArgumentNullException.ThrowIfNull(lights);
        bool night = view.Night > 0.25f;
        if (night && view.Rain > 0.7f)
        {
            return;
        }

        (int firstX, int lastX) = CloudPlacement.Grid(view.Bounds.X, view.Bounds.X + view.Bounds.Width, 0f, Grid, 0f);
        (int firstY, int lastY) = CloudPlacement.Grid(view.Bounds.Y, view.Bounds.Y + view.Bounds.Height, 0f, Grid, 0f);
        int lit = 0;
        float time = view.Low ? 0f : view.Time;
        for (int cy = firstY; cy <= lastY; cy++)
        {
            for (int cx = firstX; cx <= lastX; cx++)
            {
                uint h = SkyHash.Cell(cx, cy, 0x3C6EF372u);
                if ((h % 3u) != 0u)
                {
                    continue;
                }

                float phase = (h & 0x3Fu) * 0.1f;
                float x = (cx * Grid) + (h & 0x7Fu) + (MathF.Sin((time * 0.85f) + phase) * 14f);
                float y = (cy * Grid) + ((h >> 7) & 0x7Fu) + (MathF.Cos((time * 1.15f) + phase) * 11f);
                BiomeKind biome = atlas.BiomeAt(world, (int)MathF.Floor(x / view.TileSize), (int)MathF.Floor(y / view.TileSize));
                if (biome is not (BiomeKind.BlossomWoods or BiomeKind.LushPlains or BiomeKind.ShallowWater))
                {
                    continue;
                }

                if (!night)
                {
                    // A mote catches the sun for a moment and is faint the rest of the time.
                    bool bright = ((int)((view.Time * 1.4f) + (phase * 3f)) & 3) == 0 && !view.Low;
                    canvas.Fill(view.CellOf(x), view.CellOf(y), 1, 1, s_mote.WithAlpha(bright ? byte.MaxValue : s_mote.A));
                }
                else if (this.Firefly(canvas, in view, x, y, phase) is float glow && glow > 0f && lit < MostLights)
                {
                    lights.Add(new PointLight(new Vector2(x, y), 48f, s_fireflyCore, 0.25f * glow));
                    lit++;
                }
            }
        }
    }

    // Returns how much light it gives.
    private float Firefly(ICellCanvas canvas, in SkyView view, float x, float y, float phase)
    {
        float dusk = Math.Clamp((view.Night - 0.25f) / 0.45f, 0f, 1f);
        float glow = view.Low ? 1f : FireflyGlow.At(view.Time, phase);
        int column = view.CellOf(x);
        int row = view.CellOf(y);
        if (glow <= 0f)
        {
            canvas.Dot(column, row, s_fireflyAsleep.WithAlphaFactor(dusk * 0.7f));
            return 0f;
        }

        int side = glow >= 1f ? 2 : 1;
        canvas.Fill(column, row, side, side, s_fireflyCore.WithAlphaFactor(dusk * (0.55f + (0.45f * glow))));
        ColorRgba halo = s_fireflyHalo.WithAlphaFactor(dusk * glow);
        canvas.Fill(column - 2, row, 2, 1, halo);
        canvas.Fill(column + side, row, 2, 1, halo);
        canvas.Fill(column, row - 2, 1, 2, halo);
        canvas.Fill(column, row + side, 1, 2, halo);
        return glow * dusk;
    }
}
