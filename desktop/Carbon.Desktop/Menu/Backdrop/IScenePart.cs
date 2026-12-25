// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Cells;

namespace Carbon.Desktop.Menu.Backdrop;

/// <summary>A moving part of the title scene, drawn every frame from the moment alone, so it holds no state.</summary>
internal interface IScenePart
{
    void Draw(ICellCanvas canvas, SceneLayout layout, in SceneMoment moment);
}
