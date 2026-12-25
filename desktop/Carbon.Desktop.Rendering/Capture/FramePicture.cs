// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Capture;

/// <summary>The pixels of one frame: RGB, three bytes a pixel, the top row first, rows without padding.</summary>
public readonly record struct FramePicture(int Width, int Height, byte[] Rgb);
