// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Composition.Passes;

/// <summary>How far one frame of the world goes and how large it is drawn.</summary>
/// <param name="Width">Viewport width in pixels.</param>
/// <param name="Height">Viewport height in pixels.</param>
/// <param name="Dt">Seconds since the last frame.</param>
/// <param name="TimeScale">How fast the world's day runs.</param>
public readonly record struct FrameStep(int Width, int Height, float Dt, float TimeScale);
