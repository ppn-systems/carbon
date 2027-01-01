// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Rendering.Cells;
using Carbon.App.Rendering.World.Sky.Clouds;
using Carbon.Contracts.Maps.Environment;

namespace Carbon.Desktop.Menu.Backdrop.Scenery;

/// <summary>The title's moon, which is always full (<see cref="MoonDisc"/>).</summary>
internal sealed class MoonPainter : IScenePainting
{
    public void Paint(ICellCanvas canvas, SceneLayout layout)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(layout);
        MoonDisc.Paint(canvas, layout.MoonX, layout.MoonY, layout.MoonRadius, MoonPhase.FullMoon);
    }
}
