// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud;

namespace Carbon.ScreenshotTool.Drivers;

/// <summary>What the drivers of one world scene are built from.</summary>
/// <param name="Session">The world session.</param>
/// <param name="Hud">The HUD.</param>
/// <param name="Options">The client's options.</param>
/// <param name="Words">The tool's own words.</param>
internal sealed record CaptureSetup(IWorldSession Session, HudOverlayRenderer Hud, DesktopOptions Options, ToolWords Words);
