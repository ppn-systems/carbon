// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.World.Sky.Clouds;

namespace Carbon.Desktop.Menu.Backdrop.Scenery;

/// <summary>The one star in six that brightens and dims.</summary>
internal sealed class StarTwinkle : IScenePart
{
    public void Draw(ICellCanvas canvas, SceneLayout layout, in SceneMoment moment)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(layout);
        for (int i = 0; i < StarSky.Count; i += 6)
        {
            if (StarSky.TryPlace(layout, i, out int x, out int y))
            {
                float phase = (moment.Time * (0.9f + CellHash.Value(i, 7))) + (CellHash.Value(i, 8) * MathF.Tau);
                StarCells.Draw(canvas, x, y, i, 0.65f + (0.35f * MathF.Sin(phase)));
            }
        }
    }
}
