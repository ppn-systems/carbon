// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Audio.Environment;

/// <summary>The rain as the hero hears it.</summary>
/// <param name="Intensity">How hard it rains (0..1).</param>
/// <param name="Place">Whether that rain is heard under the sky, under a roof, or not at all.</param>
public readonly record struct Rainfall(float Intensity, RainPlace Place);
