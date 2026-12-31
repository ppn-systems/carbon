// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.VectorArt.Animation.Compiled;

namespace Carbon.Desktop.VectorArt.Animation;

/// <summary>One gesture added over whatever runs (ADR-179): a delta clip, where in it, and how much of it.</summary>
/// <param name="Clip">The gesture, or <see langword="null"/> for none.</param>
/// <param name="Time">Its normalized progress.</param>
/// <param name="Weight">Its share <c>[0..1]</c>.</param>
public readonly record struct PoseGesture(CompiledVectorAnimation? Clip, float Time, float Weight = 1f)
{
    /// <summary>Gets whether it adds anything.</summary>
    public bool IsActive => this.Clip is not null && this.Weight > 0f;
}
