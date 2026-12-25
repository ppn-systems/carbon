// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.World.Sky;

namespace Carbon.Desktop.Rendering.World.Flight;

/// <summary>Where the stars of a flight stand: in loose groups with dark sky between, clear of the moon.</summary>
internal static class FlightStarField
{
    public const int Count = 120;

    private const int Groups = 16;
    private const int MoonClearance = 22;

    /// <summary>Places star <paramref name="i"/>; returns <see langword="false"/> where the sky shows none.</summary>
    public static bool TryPlace(in FlightView view, int i, out FlightStar star)
    {
        int group = i % Groups;
        int cx = CellHash.Range(group, 1, 0, view.Columns);
        int cy = CellHash.Range(group, 2, 4, view.Rows * 55 / 100);
        float angle = CellHash.Value(i, 3) * MathF.Tau;
        float far = CellHash.Value(i, 4);
        int x = cx + (int)(MathF.Cos(angle) * far * 34f);
        int y = cy + (int)(MathF.Sin(angle) * far * 20f);
        Vector2 moon = CelestialPath.Moon(view.Hour);
        float dx = x - (moon.X * view.Columns);
        float dy = y - (moon.Y * view.Rows);
        star = new FlightStar(x, y, StarCells.SizeAt(CellHash.Value(i, 6)), i % 7 == 0);
        return y >= 1 && (dx * dx) + (dy * dy) > MoonClearance * MoonClearance;
    }
}
