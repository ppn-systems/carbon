// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Cells;

namespace Carbon.Desktop.Menu.Backdrop;

/// <summary>A still part of the title scene, painted once per window size.</summary>
internal interface IScenePainting
{
    void Paint(ICellCanvas canvas, SceneLayout layout);
}
