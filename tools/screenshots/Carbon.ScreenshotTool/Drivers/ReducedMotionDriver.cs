// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.ScreenshotTool.Drivers;

/// <summary>Turns reduced motion on for the scenario (<c>CARBON_CAPTURE_REDUCE_MOTION=1</c>).</summary>
/// <param name="setup">What the drivers are built from.</param>
internal sealed class ReducedMotionDriver(CaptureSetup setup) : CaptureDriver
{
    public override void Update(int frame) => setup.Hud.Settings.Display.ReduceMotion |= setup.Words.ReduceMotion;
}
