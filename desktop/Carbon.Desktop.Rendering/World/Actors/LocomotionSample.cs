// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>Locomotion clip for one actor this frame (ADR-063): the clip, its time on the stride phase, and the run lean.</summary>
/// <param name="Clip"><c>walk</c> or <c>run</c>.</param>
/// <param name="Time">Clip time in seconds (the stride phase times the clip duration).</param>
/// <param name="RunLean">Procedural forward lean <c>[0..1]</c> for a fast rig without a <c>run</c> clip.</param>
internal readonly record struct LocomotionSample(string Clip, float Time, float RunLean);
