// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Actors.Poses;

/// <summary>Locomotion clip for one actor this frame (ADR-063): the clip, its time on the stride phase, and how it runs.</summary>
/// <param name="Clip"><c>walk</c> or <c>run</c>.</param>
/// <param name="Time">Clip time in seconds (the stride phase times the clip duration).</param>
/// <param name="RunLean">Procedural forward lean <c>[0..1]</c> for a fast rig without a <c>run</c> clip.</param>
/// <param name="LegSwing">How much wider the legs swing than the clip has them; 1 for as drawn.</param>
internal readonly record struct LocomotionSample(string Clip, float Time, float RunLean, float LegSwing = 1f);
