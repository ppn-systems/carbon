// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Settings;

namespace Carbon.Desktop.Diagnostics;

/// <summary>The frame the debug panel is drawn in.</summary>
/// <param name="Seconds">How long the frame took.</param>
/// <param name="Top">The highest line of the canvas the panel may reach.</param>
/// <param name="Bottom">The line of the canvas the panel stands on.</param>
/// <param name="InWorld">Whether a world is drawn.</param>
/// <param name="Quality">The graphics quality the frame is drawn in.</param>
internal readonly record struct DebugOverlayFrame(double Seconds, float Top, float Bottom, bool InWorld, GraphicsQuality Quality);
