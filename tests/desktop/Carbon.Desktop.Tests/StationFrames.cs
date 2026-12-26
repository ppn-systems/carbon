// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Input;

namespace Carbon.Desktop.Tests;

/// <summary>A frame's pointer as the scene gives it to the open window.</summary>
internal static class StationFrames
{
    public static HudWindowInput Of(in DesktopInputFrame input, int width, int height) => new(
        input.MouseScreenPosition,
        width,
        height,
        input.LeftClickPressed,
        input.LeftMouseDown,
        input.RightClickPressed,
        input.ShiftHeld,
        input.ScrollSlotDelta);
}
