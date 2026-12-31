// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Sky.Clouds;

/// <summary>Draws the night's stars: points of three sizes of light, the clearer two wider than a cell,, a few of which twinkle.</summary>
internal static class StarPainter
{
    private const float Parallax = 0.96f;
    private const int MostPins = 40;
    private const int HangTiles = 4;

    private static readonly ColorRgba s_bright = new(0xFF, 0xFF, 0xFF);
    private static readonly ColorRgba s_clear = new(0xD4, 0xE2, 0xFF);
    private static readonly ColorRgba s_faint = new(0xB8, 0xCC, 0xFF);
    private static readonly ColorRgba s_milk = new(0xA8, 0xBC, 0xFF, 46);

    /// <summary>Returns how much of the stars shows at a depth of night.</summary>
    public static float ShowingAt(float night, float rain) =>
        Math.Clamp((night - 0.25f) / 0.45f, 0f, 1f) * Math.Clamp(1f - (rain * 2.5f), 0f, 1f);

    public static void Paint(ICellCanvas canvas, in SkyView view)
    {
        float showing = ShowingAt(view.Night, view.Rain);
        if (showing <= 0f)
        {
            return;
        }

        Vector2 offset = view.Camera * Parallax;
        (int firstX, int lastX) = CloudPlacement.Grid(view.Bounds.X, view.Bounds.X + view.Bounds.Width, offset.X, StarField.Step, 0f);
        (int firstY, int lastY) = CloudPlacement.Grid(view.Bounds.Y, view.Bounds.Y + view.Bounds.Height, offset.Y, StarField.Step, 0f);
        for (int gridY = firstY; gridY <= lastY; gridY++)
        {
            for (int gridX = firstX; gridX <= lastX; gridX++)
            {
                Dust(canvas, in view, gridX, gridY, offset, showing);
                if (StarField.TryAt(gridX, gridY, out Star star))
                {
                    Draw(canvas, in view, in star, offset, showing, unchecked((gridX * 31) + gridY));
                }
            }
        }
    }

    /// <summary>
    /// Adds a pin of light on each of the clearer stars over open sky, so the night's light map does not swallow them.
    /// </summary>
    public static void Light(List<PointLight> lights, SkyAtlas atlas, ChunkWorld2D world, in SkyView view)
    {
        ArgumentNullException.ThrowIfNull(lights);
        ArgumentNullException.ThrowIfNull(atlas);
        float showing = ShowingAt(view.Night, view.Rain);
        if (showing <= 0f)
        {
            return;
        }

        Vector2 offset = view.Camera * Parallax;
        (int firstX, int lastX) = CloudPlacement.Grid(view.Bounds.X, view.Bounds.X + view.Bounds.Width, offset.X, StarField.Step, 0f);
        (int firstY, int lastY) = CloudPlacement.Grid(view.Bounds.Y, view.Bounds.Y + view.Bounds.Height, offset.Y, StarField.Step, 0f);
        int lit = 0;
        for (int gridY = firstY; gridY <= lastY && lit < MostPins; gridY++)
        {
            for (int gridX = firstX; gridX <= lastX && lit < MostPins; gridX++)
            {
                if (!StarField.TryAt(gridX, gridY, out Star star) || star.Light == 0)
                {
                    continue;
                }

                Vector2 at = new((view.CellOf(star.X + offset.X) + 1) * view.Cell, (view.CellOf(star.Y + offset.Y) + 1) * view.Cell);
                if (ClearAbove(atlas, world, (int)MathF.Floor(at.X / view.TileSize), (int)MathF.Floor(at.Y / view.TileSize)))
                {
                    lights.Add(new PointLight(at, star.Light == 2 ? 7f : 4.5f, s_clear, (star.Light == 2 ? 1f : 0.7f) * showing));
                    lit++;
                }
            }
        }
    }

    // Rock and falls hang under an island, so a light there would shine on what hides the star.
    private static bool ClearAbove(SkyAtlas atlas, ChunkWorld2D world, int x, int y)
    {
        for (int up = 0; up <= HangTiles; up++)
        {
            if (!atlas.IsOpen(world, x, y - up))
            {
                return false;
            }
        }

        return true;
    }

    // A faint milk of dithered cells under the densest stars of the band.
    private static void Dust(ICellCanvas canvas, in SkyView view, int gridX, int gridY, Vector2 offset, float showing)
    {
        float x = (gridX + 0.5f) * StarField.Step;
        float y = (gridY + 0.5f) * StarField.Step;
        float band = StarField.BandAt(x, y);
        if (band <= 0f)
        {
            return;
        }

        int left = view.CellOf(x + offset.X);
        int top = view.CellOf(y + offset.Y);
        for (int i = 0; i < 9; i++)
        {
            int key = unchecked((gridX * 1543) + (gridY * 97) + (i * 613));
            if (CellHash.Value(key, 407) < band)
            {
                canvas.Fill(
                    left + CellHash.Range(key, 408, -10, 10),
                    top + CellHash.Range(key, 409, -10, 10),
                    CellHash.Range(key, 410, 1, 3),
                    1,
                    s_milk.WithAlphaFactor(showing));
            }
        }
    }

    private static void Draw(ICellCanvas canvas, in SkyView view, in Star star, Vector2 offset, float showing, int seed)
    {
        // A twinkle is a step down and back, not a swell: a star is one cell.
        bool dim = star.Twinkles && !view.Low && ((int)((view.Time * 3f) + (CellHash.Value(seed, 406) * 9f)) % 7) < 2;
        int light = Math.Max(0, star.Light - (dim ? 1 : 0));
        int x = view.CellOf(star.X + offset.X);
        int y = view.CellOf(star.Y + offset.Y);
        ColorRgba color = (light == 2 ? s_bright : light == 1 ? s_clear : s_faint).WithAlphaFactor(showing * (dim && star.Light == 0 ? 0.4f : 1f));
        // The brightest and the clear ones are wider than a cell, so the night's light map does not swallow them.
        canvas.Fill(x, y, light == 0 ? 1 : 2, light == 0 ? 1 : 2, color);
        if (light == 2)
        {
            ColorRgba arm = s_faint.WithAlphaFactor(showing * 0.75f);
            canvas.Fill(x - 1, y, 1, 2, arm);
            canvas.Fill(x + 2, y, 1, 2, arm);
            canvas.Fill(x, y - 1, 2, 1, arm);
            canvas.Fill(x, y + 2, 2, 1, arm);
        }
    }
}
