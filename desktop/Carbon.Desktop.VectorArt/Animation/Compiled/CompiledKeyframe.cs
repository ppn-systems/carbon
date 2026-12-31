// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.VectorArt.Animation.Motion;

namespace Carbon.Desktop.VectorArt.Animation.Compiled;

/// <summary>Pre-compiled keyframe pose sample for an animation track.</summary>
public readonly struct CompiledKeyframe
{
    /// <summary>Initializes a keyframe pose snapshot.</summary>
    public CompiledKeyframe(float time, BonePose[] bones, KeyframeEase ease = KeyframeEase.InOut)
    {
        this.Time = time;
        this.Bones = bones;
        this.Ease = ease;
    }

    /// <summary>Easing of the segment from this key to the next.</summary>
    public KeyframeEase Ease { get; }

    /// <summary>Normalized <c>[0..1]</c> keyframe timestamp.</summary>
    public float Time { get; }

    /// <summary>Array indexed by <see cref="VectorBoneId"/>.</summary>
    public BonePose[] Bones { get; }
}
