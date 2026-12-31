// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Scenes.Abstractions;

namespace Carbon.Desktop.CaptureHooks;

/// <summary>Per-frame menu capture hook invoked at the end of a menu scene's render pass.</summary>
internal interface IMenuSceneCapture
{
    /// <summary>Gets whether the active scene matches the requested capture target.</summary>
    bool IsEnabled { get; }

    /// <summary>Runs after all scene geometry and text have rendered.</summary>
    void AfterRender(SceneContext context, bool ready);
}
