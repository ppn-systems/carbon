// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Globalization;
using System.Numerics;
using Carbon.App.Rendering.Cells;
using Carbon.App.Rendering.World.Underground;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>
/// <c>climb_down.bmp</c> and <c>climb_up.bmp</c> from <c>--showcase</c>: the frames of both climbs in order, each a small
/// window over a flat floor so the opening at the end shows.
/// </summary>
internal sealed class DeepClimbSheet : IShowcaseSheet
{
    private const int Columns = 3;
    private const int Rows = 3;

    private static readonly float[] s_moments = [0f, 0.2f, 0.4f, 0.6f, 0.8f, 1.0f, 1.15f, 1.3f, 1.45f];
    private static readonly ColorRgba s_below = new(40, 62, 70, 255);
    private static readonly ColorRgba s_mine = new(74, 62, 52, 255);

    public void Draw(SheetSurface surface)
    {
        Film(surface, down: true, "climb_down.bmp", s_below);
        Film(surface, down: false, "climb_up.bmp", s_mine);
    }

    private static void Film(SheetSurface surface, bool down, string file, ColorRgba floor)
    {
        // A frame of half the window each way, drawn with the cell size a window of that frame would have.
        int width = surface.Width / Columns;
        int height = surface.Height / Rows;
        CellGrid grid = CellGrid.For(width, height);
        GeometryCellCanvas canvas = new(surface.Geometry) { CellSize = grid.Cell };
        surface.Clear(ColorRgba.Black);
        surface.Geometry.Begin(surface.Screen);
        for (int i = 0; i < s_moments.Length; i++)
        {
            canvas.Origin = new Vector2(i % Columns * width, i / Columns * height);
            canvas.Fill(0, 0, grid.Columns, grid.Rows, floor);
            DeepClimbFilm.Paint(canvas, in grid, s_moments[i], down, reduceMotion: false);
        }

        surface.Geometry.End();
        surface.Sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
        for (int i = 0; i < s_moments.Length; i++)
        {
            Vector2 at = new((i % Columns * width) + 6f, (i / Columns * height) + 4f);
            surface.Label(s_moments[i].ToString("0.00", CultureInfo.InvariantCulture) + "s", at, ColorRgba.White, 0.8f);
        }

        surface.Sprites.End();
        surface.Save(file);
    }
}
