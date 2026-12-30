// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.VectorArt.Animation.Motion;

namespace Carbon.Desktop.VectorArt.Animation.Compiled;

/// <summary>
/// What a rig's build lends it (ADR-179), fitted to that rig: its legs, its weight and its small acts. A gesture is a
/// delta pose added to whatever runs; offsets are already in the rig's design units.
/// </summary>
/// <param name="Kind">Which of the seven builds.</param>
/// <param name="Legs">The bones that stand on the ground.</param>
/// <param name="Weight">How it starts and stops.</param>
/// <param name="Acts">The small acts of one that stands about; a clip of the rig's own with the same name wins.</param>
/// <param name="Gestures">What it does about what happens to it.</param>
public sealed record CompiledBuild(
    BuildKind Kind, VectorBoneId[] Legs, BodyWeightProfile Weight, CompiledVectorAnimation[] Acts, BodyGestures Gestures);
