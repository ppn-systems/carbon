// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Minimap.WorldMap.Marks;

/// <summary>
/// Where the names of the marks go. The higher rank is served first; a name takes the first free place below, above, right
/// or left of its mark, and is left out rather than laid on a mark or on another name. An actor moves no name: the name lies on
/// it.
/// </summary>
internal static class MapNamePlacer
{
    private const float Gap = 1f;

    /// <summary>Places the names of <paramref name="marks"/> (lowest rank first).</summary>
    /// <param name="marks">The marks.</param>
    /// <param name="sizes">The size of each mark's name, by index; ignored for a mark without one.</param>
    /// <param name="plot">Where names may be.</param>
    /// <param name="places">Each name's box, by index; an empty box leaves the name out.</param>
    public static void Place(ReadOnlySpan<MapMark> marks, ReadOnlySpan<Vector2> sizes, in WorldMapPlot plot, Span<RectangleF> places)
    {
        places[..marks.Length].Clear();
        for (int i = marks.Length - 1; i >= 0; i--)
        {
            if (marks[i].Name is null)
            {
                continue;
            }

            for (int side = 0; side < 4; side++)
            {
                RectangleF box = Beside(marks[i].Box, sizes[i], side);
                if (IsInPlot(in box, in plot) && IsFree(in box, marks, places))
                {
                    places[i] = box;
                    break;
                }
            }
        }
    }

    private static RectangleF Beside(RectangleF mark, Vector2 size, int side)
    {
        float middleX = MathF.Round(mark.X + ((mark.Width - size.X) * 0.5f));
        float middleY = MathF.Round(mark.Y + ((mark.Height - size.Y) * 0.5f));
        return side switch
        {
            0 => new RectangleF(middleX, MathF.Ceiling(mark.Bottom + Gap), size.X, size.Y),
            1 => new RectangleF(middleX, MathF.Floor(mark.Y - Gap - size.Y), size.X, size.Y),
            2 => new RectangleF(MathF.Ceiling(mark.Right + Gap), middleY, size.X, size.Y),
            _ => new RectangleF(MathF.Floor(mark.X - Gap - size.X), middleY, size.X, size.Y),
        };
    }

    private static bool IsInPlot(in RectangleF box, in WorldMapPlot plot) =>
        plot.Contains(new Vector2(box.X, box.Y), 1f) && plot.Contains(new Vector2(box.Right, box.Bottom), 1f) &&
        plot.Contains(new Vector2(box.Right, box.Y), 1f) && plot.Contains(new Vector2(box.X, box.Bottom), 1f);

    private static bool IsFree(in RectangleF box, ReadOnlySpan<MapMark> marks, ReadOnlySpan<RectangleF> places)
    {
        for (int i = 0; i < marks.Length; i++)
        {
            if ((marks[i].Kind != MapMarkKind.Actor && marks[i].Half != Vector2.Zero && Overlaps(in box, marks[i].Box)) || (places[i].Width > 0f && Overlaps(in box, places[i])))
            {
                return false;
            }
        }

        return true;
    }

    private static bool Overlaps(in RectangleF a, in RectangleF b) => a.X < b.Right && b.X < a.Right && a.Y < b.Bottom && b.Y < a.Bottom;
}
