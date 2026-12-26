// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Feedback;

namespace Carbon.ScreenshotTool.Previews;

/// <summary>The frame a preview is shown in.</summary>
/// <param name="Width">Window width in pixels.</param>
/// <param name="Height">Window height in pixels.</param>
/// <param name="Feedback">The combat feedback of the world.</param>
internal readonly record struct PreviewFrame(int Width, int Height, CombatFeedbackTracker? Feedback);
