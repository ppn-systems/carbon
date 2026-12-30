// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud.Composition;

namespace Carbon.ScreenshotTool.Drivers;

/// <summary>What the drivers of one world scene are built from.</summary>
/// <param name="Session">The world session.</param>
/// <param name="Hud">The HUD.</param>
/// <param name="Automation">What the client does by itself.</param>
/// <param name="Paths">Where the client finds files.</param>
/// <param name="Words">The tool's own words.</param>
internal sealed record CaptureSetup(IWorldSession Session, HudOverlayRenderer Hud, AutomationOptions Automation, PathOptions Paths, ToolWords Words);
