// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.World.Sky;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Flight;

/// <summary>
/// The clouds of a flight in three depths. The balloon's climb and fall shows in them: they pass down as it rises and up as
/// it sinks, the near ones fastest.
/// </summary>
internal static class FlightClouds
{
    // Column and row as shares of the window, and size. The middle stays free for the balloon.
    private static readonly (float Column, float Row, int Size)[] s_far = [(0.06f, 0.30f, 4), (0.34f, 0.12f, 3), (0.40f, 0.52f, 4), (0.62f, 0.44f, 3), (0.93f, 0.16f, 4)];
    private static readonly (float Column, float Row, int Size)[] s_middle = [(0.14f, 0.62f, 8), (0.27f, 0.24f, 6), (0.88f, 0.56f, 9), (0.72f, 0.04f, 6)];
    private static readonly (float Column, float Row, int Size)[] s_near = [(0.02f, 0.90f, 17), (0.97f, 0.36f, 15)];

    public static void Paint(ICellCanvas canvas, in FlightView view, CloudDepth depth, float seconds, bool ascending)
    {
        SkyPalette palette = view.Palette;
        ((float Column, float Row, int Size)[] clouds, float speed) = depth switch
        {
            CloudDepth.Far => (s_far, 10f),
            CloudDepth.Middle => (s_middle, 34f),
            CloudDepth.Near or _ => (s_near, 105f),
        };

        ColorRgba lit = palette.CloudLit;
        ColorRgba body = palette.CloudBody;
        ColorRgba under = palette.CloudUnder;
        if (depth == CloudDepth.Far)
        {
            // What lies far off takes the colour of the sky behind it.
            (lit, body, under) = (Fade(lit, 170), Fade(body, 140), Fade(under, 100));
        }

        int wrap = view.Rows + 120;
        float travel = (ascending ? speed : -speed) * seconds;
        for (int i = 0; i < clouds.Length; i++)
        {
            (float column, float row, int size) = clouds[i];
            int y = ((int)((((row * view.Rows) + travel + 60f) % wrap) + wrap) % wrap) - 60;
            CloudCluster.Paint(canvas, (int)(column * view.Columns), y, size, (i & 1) != 0, lit, body, under);
        }
    }

    private static ColorRgba Fade(ColorRgba color, byte alpha) => color.WithAlpha(alpha);
}
