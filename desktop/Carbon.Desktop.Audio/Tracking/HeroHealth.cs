// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Audio.Tracking;

/// <summary>The hero's health.</summary>
/// <param name="Current">Health.</param>
/// <param name="Maximum">Maximum health (0 while unknown).</param>
/// <param name="Dead">Whether the hero is dead.</param>
public readonly record struct HeroHealth(float Current, float Maximum, bool Dead);
