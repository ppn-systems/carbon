// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Sky.Clouds;

/// <summary>A star: where it stands in its grid cell, how strong its light is (0 to 2) and whether it twinkles.</summary>
internal readonly record struct Star(float X, float Y, int Light, bool Twinkles);
