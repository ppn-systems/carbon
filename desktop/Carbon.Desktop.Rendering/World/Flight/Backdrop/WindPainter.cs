// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.World.Sky;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Flight.Backdrop;

/// <summary>Draws the wind lines of a dry flight, each brighter at its head.</summary>
internal static class WindPainter
{
    /// <summary>The colour of a line's head; its tail is fainter.</summary>
    internal static readonly ColorRgba Head = new(0xF4, 0xFA, 0xFF, 170);

    private static readonly ColorRgba s_tail = new(0xE0, 0xEE, 0xFF, 90);
    private static readonly ColorRgba s_nightHead = new(0xA8, 0xBC, 0xF0, 120);
    private static readonly ColorRgba s_nightTail = new(0x88, 0x9C, 0xD8, 60);

    public static void Paint(ICellCanvas canvas, in FlightView view, float travel, bool ascending)
    {
        bool night = view.Palette == SkyPalette.Night;
        ColorRgba head = night ? s_nightHead : Head;
        ColorRgba tail = night ? s_nightTail : s_tail;
        for (int group = 0; group < WindPath.Groups; group++)
        {
            for (int i = 0; i < WindPath.InGroup; i++)
            {
                WindLine line = WindPath.Place(in view, group, i, travel, ascending);
                int lead = line.Length / 2;

                // The head of a line is the end it travels with.
                int headAt = FlightHeading.Stream(ascending) < 0 ? line.X : line.X + line.Length - lead;
                int tailAt = FlightHeading.Stream(ascending) < 0 ? line.X + lead : line.X;
                canvas.Fill(headAt, line.Y, lead, 1, head);
                canvas.Fill(tailAt, line.Y, line.Length - lead, 1, tail);
            }
        }
    }
}
