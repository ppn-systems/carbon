// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.VectorArt.Animation.Compiled;

namespace Carbon.Desktop.VectorArt.Animation;

/// <summary>
/// Per-draw animation layers composed over a rig's base clip (ADR-063): the previous clip's pose fading out after a clip
/// switch, the gestures added over it (a small act, a stance, a feeling, a hit, a fall), spring lag on the Cape and Tail bones, and a procedural forward lean for rigs that move faster than their walk without a <c>run</c> clip. A default value adds nothing, so callers that do not track actors draw the base clip alone.
/// </summary>
public readonly struct RigPoseLayers
{
    /// <summary>Gets the clip that was playing before the switch, or <see langword="null"/> for none.</summary>
    public CompiledVectorAnimation? FromClip { get; init; }

    /// <summary>Gets the time at which <see cref="FromClip"/> is held while it fades out.</summary>
    public float FromTime { get; init; }

    /// <summary>Gets whether <see cref="FromTime"/> is normalized.</summary>
    public bool FromIsNormalized { get; init; }

    /// <summary>Gets the weight of <see cref="FromClip"/> <c>[0..1]</c>; 0 shows the base clip alone.</summary>
    public float FromWeight { get; init; }

    /// <summary>Gets the procedural run lean <c>[0..1]</c> (side views only; 0 for none).</summary>
    public float RunLean { get; init; }

    /// <summary>Gets how much wider the legs swing than the clip has them (a run made from the walk); 0 or 1 for as drawn.</summary>
    public float LegSwing { get; init; }

    /// <summary>Gets the art pixels the body sinks as it sets off or halts; 0 for none.</summary>
    public float SinkPixels { get; init; }

    /// <summary>Gets the lean of a start or stop in screen terms (side views only; positive puts the head to the east).</summary>
    public float LeanRadians { get; init; }

    /// <summary>Gets the small act of one that stands about.</summary>
    public PoseGesture Act { get; init; }

    /// <summary>Gets the stance it holds itself in: weary, or a head kept low after giving up.</summary>
    public PoseGesture Bearing { get; init; }

    /// <summary>Gets what a feeling does just now: noticing, giving up or being glad.</summary>
    public PoseGesture Mood { get; init; }

    /// <summary>Gets the give of a body that was hit, on the side of the blow.</summary>
    public PoseGesture Hurt { get; init; }

    /// <summary>Gets the fall of a body that was struck down.</summary>
    public PoseGesture Fall { get; init; }

    /// <summary>Gets the seconds left of the hit the actor is showing; 0 when it was not just hit.</summary>
    public float HitRemaining { get; init; }

    /// <summary>Gets the Cape bone's spring rotation offset in radians.</summary>
    public float CapeRadians { get; init; }

    /// <summary>Gets the Tail bone's spring rotation offset in radians.</summary>
    public float TailRadians { get; init; }

    /// <summary>Gets the clip the legs follow while the rest does the base clip (walking with busy hands), or <see langword="null"/>.</summary>
    public CompiledVectorAnimation? LegsClip { get; init; }

    /// <summary>Gets the seconds into <see cref="LegsClip"/>.</summary>
    public float LegsTime { get; init; }

    /// <summary>Gets whether the trunk and head stay upright over their place (Reduce Motion): the arms still move.</summary>
    public bool Upright { get; init; }

    /// <summary>Gets whether a previous pose is still fading out.</summary>
    public bool HasCrossFade => this.FromClip is not null && this.FromWeight > 0f;
}
