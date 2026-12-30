// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Input;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Graphics.Windowing.Window;

namespace Carbon.Desktop.Input;

/// <summary>The full screen key, read in every scene. The window itself keeps Alt+Enter.</summary>
internal static class FullscreenShortcut
{
    public static void Apply(IGameWindow window, object? scene, KeyBindings keys)
    {
        if (scene is IKeyCaptureHost { IsCapturingKey: true } || !DesktopInputController.Poll(window.Input, keys).FullscreenPressed)
        {
            return;
        }

        window.SetDisplayMode(DisplayModeRules.Toggle(window.DisplayMode, window.LastFullMode));
    }
}
