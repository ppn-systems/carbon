// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Menu.Backdrop;

/// <summary>One layer of the title scene.</summary>
/// <param name="Depth">Cells it moves at most as the pointer crosses the window.</param>
/// <param name="Kind">How it is drawn.</param>
/// <param name="Painting">Its still painting, or <see langword="null"/>.</param>
/// <param name="Part">Its moving part, or <see langword="null"/>.</param>
internal sealed record SceneLayer(int Depth, SceneLayerKind Kind, IScenePainting? Painting, IScenePart? Part)
{
    public static SceneLayer Still(int depth, IScenePainting painting, SceneLayerKind kind = SceneLayerKind.Plain) =>
        new(depth, kind, painting, null);

    public static SceneLayer Moving(int depth, IScenePart part, SceneLayerKind kind = SceneLayerKind.Plain) =>
        new(depth, kind, null, part);
}
