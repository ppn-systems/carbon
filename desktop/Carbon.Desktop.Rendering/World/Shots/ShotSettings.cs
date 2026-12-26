// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Shots;

/// <summary>What the player's settings ask of shots and their bursts.</summary>
/// <param name="Low">Whether the preset is Low: no lights, half the tail and the parts.</param>
/// <param name="ReduceFlashes">Whether nothing pulses, peaks white or gives light.</param>
/// <param name="ReduceMotion">Whether a shot holds one pose and a burst is one still picture.</param>
internal readonly record struct ShotSettings(bool Low, bool ReduceFlashes, bool ReduceMotion);
