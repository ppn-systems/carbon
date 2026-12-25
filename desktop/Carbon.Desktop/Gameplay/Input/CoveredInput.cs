// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Input;

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>
/// What is left of a frame's input while the screen is covered: no step, press, key or button. The pointer keeps its
/// place, and the keys that act on the picture itself (hiding the HUD, a screenshot, the debug overlay) still do.
/// </summary>
internal static class CoveredInput
{
    public static DesktopInputFrame Of(in DesktopInputFrame input) => default(DesktopInputFrame) with
    {
        MouseScreenPosition = input.MouseScreenPosition,
        ToggleHudPressed = input.ToggleHudPressed,
        ScreenshotPressed = input.ScreenshotPressed,
        ToggleDebugPressed = input.ToggleDebugPressed,
    };
}
