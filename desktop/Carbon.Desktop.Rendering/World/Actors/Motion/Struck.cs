// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Actors.Motion;

/// <summary>How a figure answers its last hit this frame.</summary>
/// <param name="Age">Seconds since it; negative when there was none.</param>
/// <param name="FromBehind">Whether the blow came from behind it.</param>
/// <param name="Away">The way the blow drives it, of length 1.</param>
/// <param name="Strength">1, or half for a graze.</param>
internal readonly record struct Struck(float Age, bool FromBehind, System.Numerics.Vector2 Away, float Strength);
