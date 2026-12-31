// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.VectorArt.Animation.Motion;
using Carbon.Desktop.VectorArt.Animation.Poses;

namespace Carbon.Desktop.VectorArt.Animation.Compiled;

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

    /// <summary>
    /// World height of the rig the clip was made for, so a stride grows and shrinks with the figure drawn (0 = unknown).
    /// </summary>
    public float MadeForHeight { get; init; }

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

    /// <summary>Samples the clip into <paramref name="outBones"/> with zero allocations.</summary>
    /// <param name="timeOrNormalizedProgress">Seconds, or normalized progress when <paramref name="isNormalized"/>.</param>
    /// <param name="isNormalized">Whether the time is normalized.</param>
    /// <param name="outBones">Pose output, indexed by <see cref="VectorBoneId"/>.</param>
    public void Sample(float timeOrNormalizedProgress, bool isNormalized, Span<BonePose> outBones)
    {
        for (int b = 0; b < outBones.Length; b++)
        {
            outBones[b] = BonePose.Identity;
        }

        if (this.Keyframes.Length == 0)
        {
            return;
        }

        float normT = this.NormalizedTime(timeOrNormalizedProgress, isNormalized);
        CompiledKeyframe[] kfs = this.Keyframes;
        if (kfs.Length == 1 || normT <= kfs[0].Time)
        {
            kfs[0].Bones.AsSpan(0, Math.Min(outBones.Length, kfs[0].Bones.Length)).CopyTo(outBones);
            return;
        }

        CompiledKeyframe last = kfs[^1];
        if (normT >= last.Time)
        {
            last.Bones.AsSpan(0, Math.Min(outBones.Length, last.Bones.Length)).CopyTo(outBones);
            return;
        }

        for (int i = 0; i < kfs.Length - 1; i++)
        {
            CompiledKeyframe a = kfs[i];
            CompiledKeyframe b = kfs[i + 1];
            if (normT >= a.Time && normT <= b.Time)
            {
                float span = MathF.Max(0.0001f, b.Time - a.Time);
                float linearAlpha = Math.Clamp((normT - a.Time) / span, 0f, 1f);
                // Per-key easing (default smoothstep, which keeps breathing and limb reversal soft).
                float alpha = KeyframeEasing.Apply(a.Ease, linearAlpha);
                int count = Math.Min(outBones.Length, (int)VectorBoneId.Count);
                for (int boneIdx = 0; boneIdx < count; boneIdx++)
                {
                    outBones[boneIdx] = BonePose.Lerp(a.Bones[boneIdx], b.Bones[boneIdx], alpha);
                }

                return;
            }
        }
    }

    /// <summary>Gets the normalized <c>[0..1]</c> clip time for a time in seconds or a normalized progress.</summary>
    /// <param name="timeOrNormalizedProgress">Seconds, or normalized progress when <paramref name="isNormalized"/>.</param>
    /// <param name="isNormalized">Whether the time is normalized.</param>
    /// <returns>Normalized clip time.</returns>
    public float NormalizedTime(float timeOrNormalizedProgress, bool isNormalized)
    {
        if (isNormalized)
        {
            return Math.Clamp(timeOrNormalizedProgress, 0f, 1f);
        }

        if (this.Loop)
        {
            float m = timeOrNormalizedProgress % this.Duration;
            if (m < 0f)
            {
                m += this.Duration;
            }

            return m / this.Duration;
        }

        return Math.Clamp(timeOrNormalizedProgress / this.Duration, 0f, 1f);
    }
}
