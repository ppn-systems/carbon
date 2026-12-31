// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Input;

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>What a window reads of one frame of the device's input.</summary>
internal static class WindowFrames
{
    /// <summary>
    /// Gets the window's share of a frame, its pointer still in window pixels. The drop key is nobody's while a text box
    /// or the chat line has the keyboard.
    /// </summary>
    public static HudWindowInput Of(in DesktopInputFrame input, int windowWidth, int windowHeight, float dt = 0f, bool typing = false) => new(
        input.MouseScreenPosition,
        windowWidth,
        windowHeight,
        input.LeftClickPressed,
        input.LeftMouseDown,
        input.RightClickPressed,
        input.ShiftHeld,
        input.ScrollSlotDelta,
        input.ConfirmPressed,
        input.ChatTabPressed,
        input.MiddleClickPressed || input.PingPressed,
        input.PingKind,
        input.CtrlHeld,
        input.AltHeld,
        input.DropItemPressed && !typing,
        dt);
}
