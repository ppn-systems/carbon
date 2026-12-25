// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Hud.Minimap.Land;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Minimap.WorldMap;

/// <summary>
/// The clouds on the plate of unexplored ground: clusters of 4 pixel cells, 24 to 56 pixels wide with bare plate between,
/// lit on top and left. They hold to places of the world and drift slowly. Explored land is drawn over them.
/// </summary>
internal static class FogClouds
{
    internal const float Cell = 4f;
    internal const float DriftPerSecond = 2f;

    // A lattice step is a power of two of tiles that is this many pixels or more, and less than twice as many.
    private const float MinSpacing = 48f;
    private const int Columns = 16;
    private const int Rows = 11;
    private const int Puffs = 3;
    private const float PuffStep = 3.2f;
    private const int ChanceSalt = 41;
    private const int PuffSalt = 43;

    /// <summary>Draws the clouds over <paramref name="clip"/>; <paramref name="seconds"/> moves them.</summary>
    public static void Draw(SpriteBatch spriteBatch, NineSliceUiSkin skin, in WorldMapView view, in RectangleF clip, double seconds)
    {
        float step = StepTiles(view.PixelsPerTile);
        float spacing = step * view.PixelsPerTile;
        float drift = (float)(seconds * DriftPerSecond);
        Vector2 origin = view.Project(0f, 0f) + new Vector2(drift, 0f);
        float reach = Columns * Cell;
        int firstX = (int)MathF.Floor((clip.X - reach - origin.X) / spacing);
        int lastX = (int)MathF.Ceiling((clip.Right + reach - origin.X) / spacing);
        int firstY = (int)MathF.Floor((clip.Y - reach - origin.Y) / spacing);
        int lastY = (int)MathF.Ceiling((clip.Bottom + reach - origin.Y) / spacing);
        int level = (int)MathF.Round(MathF.Log2(step));
        Span<bool> cells = stackalloc bool[Columns * Rows];
        for (int j = firstY; j <= lastY; j++)
        {
            for (int i = firstX; i <= lastX; i++)
            {
                uint chance = TileHash.At(i, j, ChanceSalt + level);
                if (chance % 100 >= 68)
                {
                    continue;
                }

                // A cluster sits off the lattice point, so no rows of clouds appear.
                float jitterX = Unit(chance >> 8) - 0.5f;
                float jitterY = Unit(chance >> 16) - 0.5f;
                float x = origin.X + ((i + (jitterX * 0.9f)) * spacing);
                float y = origin.Y + ((j + (jitterY * 0.9f)) * spacing);
                Shape(cells, i, j, level);
                DrawCells(spriteBatch, skin, cells, new Vector2(MathF.Round(x), MathF.Round(y)), in clip);
            }
        }
    }

    // A number from 0 to 0.99 out of a hash.
    private static float Unit(uint hash) => hash % 100 / 100f;

    private static float StepTiles(float pixelsPerTile)
    {
        float tiles = 1f;
        while (tiles * pixelsPerTile < MinSpacing && tiles < 4096f)
        {
            tiles *= 2f;
        }

        return tiles;
    }

    // Flat ellipses side by side: one heap with a bumpy top.
    private static void Shape(Span<bool> cells, int i, int j, int level)
    {
        cells.Clear();

        // One to three heaps, so a small tuft and a long bank both occur.
        int puffs = 1 + (int)(TileHash.At(i, j, PuffSalt - level) % Puffs);
        for (int puff = 0; puff < puffs; puff++)
        {
            uint h = TileHash.At((i * Puffs) + puff, j, PuffSalt + level);
            float rx = 2.5f + (Unit(h) * 2.5f);
            float ry = 1.6f + (Unit(h >> 8) * (puff == 1 ? 2.6f : 1.4f));
            float cx = (Columns * 0.5f) + ((puff - ((puffs - 1) * 0.5f)) * PuffStep);
            float cy = 8f - ry + (Unit(h >> 16) * 0.8f);
            for (int row = 0; row < Rows; row++)
            {
                for (int column = 0; column < Columns; column++)
                {
                    float dx = (column + 0.5f - cx) / rx;
                    float dy = (row + 0.5f - cy) / ry;
                    cells[(row * Columns) + column] |= (dx * dx) + (dy * dy) <= 1f;
                }
            }
        }
    }

    // Runs of one colour in a row make one quad.
    private static void DrawCells(SpriteBatch spriteBatch, NineSliceUiSkin skin, ReadOnlySpan<bool> cells, Vector2 centre, in RectangleF clip)
    {
        Vector2 corner = centre - new Vector2(Columns * Cell * 0.5f, Rows * Cell * 0.5f);
        for (int row = 0; row < Rows; row++)
        {
            int start = 0;
            ColorRgba? run = null;
            for (int column = 0; column <= Columns; column++)
            {
                ColorRgba? color = column < Columns && cells[(row * Columns) + column]
                    ? Lit(cells, column, row) ? MapColors.CloudLit : MapColors.Cloud
                    : null;
                if (color == run)
                {
                    continue;
                }

                if (run is ColorRgba ended)
                {
                    Fill(spriteBatch, skin, new RectangleF(corner.X + (start * Cell), corner.Y + (row * Cell), (column - start) * Cell, Cell), in clip, ended);
                }

                run = color;
                start = column;
            }
        }
    }

    private static bool Lit(ReadOnlySpan<bool> cells, int column, int row) =>
        row == 0 || column == 0 || !cells[((row - 1) * Columns) + column] || !cells[(row * Columns) + column - 1];

    private static void Fill(SpriteBatch spriteBatch, NineSliceUiSkin skin, RectangleF rect, in RectangleF clip, ColorRgba color)
    {
        float x0 = MathF.Max(rect.X, clip.X);
        float y0 = MathF.Max(rect.Y, clip.Y);
        float x1 = MathF.Min(rect.Right, clip.Right);
        float y1 = MathF.Min(rect.Bottom, clip.Bottom);
        if (x1 > x0 && y1 > y0)
        {
            skin.DrawFill(spriteBatch, new RectangleF(x0, y0, x1 - x0, y1 - y0), color);
        }
    }
}
