// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.VectorArt.Animation.Poses;

namespace Carbon.Desktop.VectorArt.Animation;

/// <summary>Pre-compiled bone animation clip.</summary>
public sealed class CompiledVectorAnimation
{
    private readonly float[]? _wristKeys;

    /// <summary>Initializes a compiled animation track.</summary>
    public CompiledVectorAnimation(float duration, bool loop, CompiledKeyframe[] keyframes, AttackPhaseMarks? phaseMarks = null, float? blendInSeconds = null, float strideLength = 0f, float[]? wristKeys = null)
    {
        _wristKeys = wristKeys;
        this.StrideLength = MathF.Max(0f, strideLength);
        this.BlendInSeconds = MathF.Max(0f, blendInSeconds ?? (loop ? DefaultLoopBlendInSeconds : DefaultOneShotBlendInSeconds));
        this.Duration = MathF.Max(0.05f, duration);
        this.Loop = loop;
        this.Keyframes = keyframes;
        this.PhaseMarks = phaseMarks ?? AttackPhaseMarks.Default;
    }

    /// <summary>Cross-fade into a looping clip when <c>blendIn</c> is not set (idle, walk, swim).</summary>
    public const float DefaultLoopBlendInSeconds = 0.1f;

    /// <summary>Cross-fade into a one-shot clip when <c>blendIn</c> is not set; short so attack contact frames stay on time.</summary>
    public const float DefaultOneShotBlendInSeconds = 0.04f;

    /// <summary>Seconds over which the previous clip's pose fades out when this clip starts (<c>blendIn</c>, ADR-063).</summary>
    public float BlendInSeconds { get; }

    /// <summary>Held-item wrist angles at the attack keys (<c>wrist</c>, see <see cref="HeroAttackPose.WristDegrees"/>); empty when unset.</summary>
    public ReadOnlySpan<float> WristKeys => _wristKeys;

    /// <summary>World units the actor travels per loop of this locomotion clip (<c>strideLength</c>; 0 = not set).</summary>
    public float StrideLength { get; }

    /// <summary>Normalized clip times at which each server attack phase ends (attack clips only).</summary>
    public AttackPhaseMarks PhaseMarks { get; }

    /// <summary>Clip duration in seconds.</summary>
    public float Duration { get; }

    /// <summary>Whether the clip loops continuously.</summary>
    public bool Loop { get; }

    /// <summary>Ordered keyframes sorted by normalized timestamp.</summary>
    public CompiledKeyframe[] Keyframes { get; }
}
