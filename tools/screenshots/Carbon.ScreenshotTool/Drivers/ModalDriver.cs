// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.ScreenshotTool.Drivers;

/// <summary>
/// Opens the window of <c>CARBON_CAPTURE_MODAL</c> once the world has settled, unless another driver stages it, and holds
/// the capture until it has risen into place.
/// </summary>
/// <param name="setup">What the drivers are built from.</param>
/// <param name="staged">Whether another driver brings this window up.</param>
internal sealed class ModalDriver(CaptureSetup setup, bool staged) : CaptureDriver
{
    private const int OpenFrame = 15;
    private const int SettleFrames = 45;

    // A station's crafting window drops its list when the station is out of reach: it opens once the work has built it.
    private const int BuiltFrame = 500;

    private readonly string _modal = setup.Automation.CaptureModal;
    private readonly int _open = setup.Automation.CaptureModal.StartsWith("craft_", StringComparison.Ordinal) ? BuiltFrame : OpenFrame;

    public override void AfterRender(in CaptureFrame view)
    {
        if (view.Frame == _open && _modal.Length > 0 && !staged)
        {
            CaptureModalOpener.Open(setup.Hud, setup.Session, _modal, setup.Words, setup.Paths.ModsDirectory);
        }
    }

    public override bool IsCaptureWaiting(in CaptureFrame view) => _modal.Length > 0 && view.Frame < _open + SettleFrames;
}
