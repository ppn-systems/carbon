// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.World.Sky;
using Carbon.Desktop.Rendering.World.Sky.Clouds;

namespace Carbon.Desktop.Rendering.World.Flight.Backdrop;

/// <summary>
/// The nearest clouds, which sweep past at the end of a flight: a thick band that crosses the window and takes the film
/// with it, so that the world shows behind. They pass down when the balloon rose and up when it sank.
/// </summary>
internal static class CloudSweep
{
    private const int LumpSize = 11;

    /// <summary>Returns the rows of the film that still show, <paramref name="sweep"/> of the way through.</summary>
    public static (int From, int To) Film(int rows, float sweep, bool ascending)
    {
        if (sweep <= 0f)
        {
            return (0, rows);
        }

        int middle = Middle(rows, sweep, ascending);
        return ascending ? (Math.Clamp(middle, 0, rows), rows) : (0, Math.Clamp(middle, 0, rows));
    }

    public static void Paint(ICellCanvas canvas, in FlightView view, float sweep, bool ascending)
    {
        if (sweep <= 0f || sweep >= 1f)
        {
            return;
        }

        SkyPalette palette = view.Palette;
        int middle = Middle(view.Rows, sweep, ascending);
        int half = Half(view.Rows);

        // Lumps along both rims hide the straight edges of the band.
        for (int i = -1; (i * 40) < view.Columns + 40; i++)
        {
            int x = (i * 40) + CellHash.Range(i, 131, -8, 8);
            CloudCluster.Paint(canvas, x, middle - half + 6 + CellHash.Range(i, 132, -5, 5), LumpSize, (i & 1) != 0, palette.CloudLit, palette.CloudBody, palette.CloudUnder);
        }

        canvas.Fill(0, middle - half, view.Columns, 2 * half, palette.CloudBody);
        for (int i = -1; (i * 34) < view.Columns + 40; i++)
        {
            int x = (i * 34) + CellHash.Range(i, 133, -8, 8);
            CloudCluster.Paint(canvas, x, middle + half + 6 + CellHash.Range(i, 134, -4, 6), LumpSize - 1, (i & 1) == 0, palette.CloudBody, palette.CloudBody, palette.CloudUnder);
        }

        for (int i = 0; (i * 90) < view.Columns; i++)
        {
            int x = (i * 90) + CellHash.Range(i, 135, 0, 40);
            CloudCluster.Paint(canvas, x, middle + CellHash.Range(i, 136, -half / 3, half / 2), LumpSize, (i & 1) != 0, palette.CloudLit, palette.CloudBody, palette.CloudUnder);
        }
    }

    private static int Half(int rows) => rows / 7;

    // From just past one edge of the window to just past the other, lumps and all.
    private static int Middle(int rows, float sweep, bool ascending)
    {
        int reach = Half(rows) + CloudCluster.Height(LumpSize) + 8;
        float eased = sweep * sweep * (3f - (2f * sweep));
        int travelled = (int)(eased * (rows + (2 * reach)));
        return ascending ? travelled - reach : rows + reach - travelled;
    }
}
