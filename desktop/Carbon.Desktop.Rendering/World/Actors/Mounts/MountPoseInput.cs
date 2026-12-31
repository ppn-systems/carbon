// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;

namespace Carbon.Desktop.Rendering.World.Actors.Mounts;

/// <summary>What shapes an animal's skeleton this frame.</summary>
/// <param name="Clip">The clip it plays.</param>
/// <param name="Time">Seconds into the clip.</param>
/// <param name="Layers">The clip it fades from.</param>
/// <param name="Life">What it does while it stands.</param>
/// <param name="Sink">How far a start presses it down, 0 to 1.</param>
/// <param name="Brace">How hard a stop braces its front legs, 0 to 1.</param>
internal readonly record struct MountPoseInput(
    CompiledVectorAnimation Clip,
    float Time,
    RigPoseLayers Layers,
    MountIdleLife Life,
    float Sink,
    float Brace);
