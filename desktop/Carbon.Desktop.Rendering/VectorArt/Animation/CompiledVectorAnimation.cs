// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.VectorArt.Animation;

/// <summary>Pre-compiled bone animation clip.</summary>
public sealed class CompiledVectorAnimation
{
    /// <summary>Initializes a compiled animation track.</summary>
    public CompiledVectorAnimation(float duration, bool loop, CompiledKeyframe[] keyframes, AttackPhaseMarks? phaseMarks = null)
    {
        this.Duration = MathF.Max(0.05f, duration);
        this.Loop = loop;
        this.Keyframes = keyframes;
        this.PhaseMarks = phaseMarks ?? AttackPhaseMarks.Default;
    }

    /// <summary>Normalized clip times at which each server attack phase ends (attack clips only).</summary>
    public AttackPhaseMarks PhaseMarks { get; }

    /// <summary>Clip duration in seconds.</summary>
    public float Duration { get; }

    /// <summary>Whether the clip loops continuously.</summary>
    public bool Loop { get; }

    /// <summary>Ordered keyframes sorted by normalized timestamp.</summary>
    public CompiledKeyframe[] Keyframes { get; }
}
