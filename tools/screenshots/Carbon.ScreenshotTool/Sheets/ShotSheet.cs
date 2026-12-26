// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Effects.Skills;
using Carbon.Desktop.Rendering.World.Shots;
using Carbon.Graphics.Batching.Common;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>
/// Every row of the table of shots in flight the eight ways, and its burst at four ages, over grass, sand and snow, in colour
/// and in one ink.
/// </summary>
internal sealed class ShotSheet : IShowcaseSheet
{
    private const int RowsPerPage = 10;
    private const float Art = 2f;
    private const float CellWidth = 104f;
    private const float CellHeight = 70f;
    private const float Left = 30f;

    private static readonly float[] s_ages = [0.02f, 0.085f, 0.15f, 0.19f];
    private static readonly ColorRgba[] s_grounds = [new(92, 148, 62), new(214, 190, 130), new(225, 235, 242)];

    public void Draw(SheetSurface surface)
    {
        ReadOnlySpan<ShotKind> rows = ShotTable.Rows;
        for (int page = 0; page * RowsPerPage < rows.Length; page++)
        {
            int first = page * RowsPerPage;
            ReadOnlySpan<ShotKind> shown = rows.Slice(first, Math.Min(RowsPerPage, rows.Length - first));
            DrawPage(surface, shown, ink: false, $"shots_{page + 1}.bmp");
            DrawPage(surface, shown, ink: true, $"shots_ink_{page + 1}.bmp");
        }
    }

    private static void DrawPage(SheetSurface surface, ReadOnlySpan<ShotKind> rows, bool ink, string file)
    {
        if (ink)
        {
            surface.Clear(SheetColours.Black);
        }
        else
        {
            surface.Clear(SheetColours.Page);
        }

        surface.Geometry.MinLineThickness = Art;
        surface.Geometry.Begin(surface.Screen);
        PixelQuad[] record = new PixelQuad[PixelSurface.MaxQuads];
        for (int row = 0; row < rows.Length; row++)
        {
            for (int column = 0; column < ShotSprite.Ways + s_ages.Length; column++)
            {
                RectangleF cell = new(Left + (column * CellWidth), 8f + (row * CellHeight), CellWidth - 4f, CellHeight - 4f);
                if (!ink)
                {
                    surface.Geometry.FillRectangle(cell, s_grounds[column % s_grounds.Length]);
                }

                Vector2 middle = new(cell.X + (cell.Width * 0.5f), cell.Y + (cell.Height * 0.5f));
                PixelSurface pixels = new(record, Art);
                Paint(ref pixels, rows[row], middle, column);
                for (int i = 0; i < pixels.Quads; i++)
                {
                    Fill(surface, in record[i], ink);
                }
            }
        }

        surface.Geometry.End();
        surface.Geometry.MinLineThickness = 0f;
        surface.Sprites.Begin(transformMatrix: surface.Screen);
        for (int row = 0; row < rows.Length; row++)
        {
            surface.Label($"{rows[row].Number}", new Vector2(4f, 30f + (row * CellHeight)), SheetColours.White, 0.75f);
        }

        surface.Sprites.End();
        surface.Save(file);
    }

    private static void Paint(ref PixelSurface pixels, ShotKind kind, Vector2 middle, int column)
    {
        if (column < ShotSprite.Ways)
        {
            (int x, int y) = ShotSprite.Step(column);
            ShotPainter.Paint(ref pixels, middle, new Vector2(x, y), kind, second: false, ShotSide.IsMonsters(kind.Number), default);
            return;
        }

        ShotBurstPainter.Paint(ref pixels, kind, middle, Vector2.UnitX, s_ages[column - ShotSprite.Ways], default);
    }

    // In one ink every colour is white and the dark outline is left to the ground, so that shape alone tells.
    private static void Fill(SheetSurface surface, in PixelQuad quad, bool ink)
    {
        ColorRgba colour = quad.Colour;
        if (ink)
        {
            if (colour.R == ShotPalette.Outline.R && colour.G == ShotPalette.Outline.G && colour.B == ShotPalette.Outline.B)
            {
                return;
            }

            colour = SheetColours.White.WithAlpha(colour.A);
        }

        surface.Geometry.FillRectangle(new RectangleF(quad.X * Art, quad.Y * Art, quad.Width * Art, quad.Height * Art), colour);
    }
}
