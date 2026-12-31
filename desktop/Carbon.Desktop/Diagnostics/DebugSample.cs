// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Settings;

namespace Carbon.Desktop.Diagnostics;

/// <summary>What only the frame being drawn knows about the debug facts.</summary>
/// <param name="Fps">Frames a second.</param>
/// <param name="WorstFrameMs">The longest frame of the last second.</param>
/// <param name="DrawCalls">The draw calls of a frame, without the panel's own.</param>
/// <param name="Vertices">The vertices of a frame, without the panel's own.</param>
/// <param name="InWorld">Whether a world is drawn, and so the hero stands somewhere.</param>
/// <param name="Quality">The graphics quality the frame is drawn in.</param>
internal readonly record struct DebugSample(int Fps, int WorstFrameMs, long DrawCalls, long Vertices, bool InWorld, GraphicsQuality Quality);
