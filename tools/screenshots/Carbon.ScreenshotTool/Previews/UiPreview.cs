// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Input;
using Carbon.ScreenshotTool.Drivers;

namespace Carbon.ScreenshotTool.Previews;

/// <summary>
/// One entry of <c>CARBON_UI_PREVIEW</c>: a state the scenario asks to see, with what it does in a frame, whether the capture
/// waits for it and why it failed. It is asked as one of the drivers, and for the pointer and the frame besides.
/// </summary>
internal abstract class UiPreview : CaptureDriver
{
    /// <summary>Returns the frame's input, with what the preview does to the pointer.</summary>
    public override DesktopInputFrame PinInput(in DesktopInputFrame input) => input;

    /// <summary>Shows the state before the frame is drawn. Returns where the pointer is to be, or <see langword="null"/>.</summary>
    public virtual Vector2? Apply(in PreviewFrame frame) => null;
}
