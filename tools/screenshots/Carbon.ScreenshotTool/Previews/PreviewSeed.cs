// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud.Composition;

namespace Carbon.ScreenshotTool.Previews;

/// <summary>What a preview is made from.</summary>
/// <param name="Session">The world session.</param>
/// <param name="Hud">The HUD.</param>
/// <param name="Words">The tool's own words.</param>
/// <param name="Name">The scenario's whole value.</param>
/// <param name="Argument">What follows the entry's prefix; empty for an entry without one.</param>
internal sealed record PreviewSeed(IWorldSession Session, HudOverlayRenderer Hud, ToolWords Words, string Name, string Argument);
