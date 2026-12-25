// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.World.Sky;

namespace Carbon.Desktop.Rendering.World.Flight;

/// <summary>The few stars of a night that brighten and dim; the others are painted still.</summary>
internal static class FlightTwinkles
{
    public static void Paint(ICellCanvas canvas, in FlightView view, float time)
    {
        for (int i = 0; i < FlightStarField.Count; i++)
        {
            if (FlightStarField.TryPlace(in view, i, out FlightStar star) && star.Twinkles)
            {
                float phase = (time * (5f + (3f * CellHash.Value(i, 7)))) + (CellHash.Value(i, 8) * MathF.Tau);
                StarCells.Draw(canvas, star.X, star.Y, star.Size, i % 4 == 0, 0.6f + (0.4f * MathF.Sin(phase)));
            }
        }
    }
}
