// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.VectorArt.Animation;

namespace Carbon.Desktop.Rendering.World.Actors.Motion;

/// <summary>
/// How a figure moves, asked by the hero, the others, the mounts and the pose a dead one falls from: the clip and its
/// time, and the layers over it. It decides from what it is told and from what <see cref="FigureMemory"/> kept.
/// </summary>
internal sealed class FigureAnimator
{
    private readonly FigureMemory _memory = new();

    /// <summary>Gets or sets this frame's wind, for the capes.</summary>
    public WindField Wind { get; set; }

    /// <summary>Gets the number of figures remembered.</summary>
    public int Count => _memory.Count;

    /// <summary>
    /// Records the clip <paramref name="key"/> shows this frame and returns the layer that fades the previous one out.
    /// </summary>
    /// <param name="key">Network id (or a reserved key for the local player).</param>
    /// <param name="rig">The figure's rig.</param>
    /// <param name="clipName">Clip shown this frame (falls back to <c>idle</c> like the renderer).</param>
    /// <param name="time">Clip time in seconds, or normalized progress.</param>
    /// <param name="isNormalized">Whether <paramref name="time"/> is normalized.</param>
    /// <param name="animTime">Render clock in seconds.</param>
    public RigPoseLayers Show(ulong key, CompiledVectorRig rig, string clipName, float time, bool isNormalized, float animTime)
    {
        ArgumentNullException.ThrowIfNull(rig);
        _ = rig.TryResolveClip(clipName, "idle", out CompiledVectorAnimation? clip);
        ref FigureRecord record = ref _memory.Of(key, animTime);
        if (!ReferenceEquals(record.Rig, rig))
        {
            record.Rig = rig;
            record.Fade.Start(clip, time, isNormalized, animTime);
            return default;
        }

        return record.Fade.Show(clip, time, isNormalized, animTime);
    }

    /// <summary>Advances the stride of <paramref name="key"/> by the distance it moved and picks <c>walk</c> or <c>run</c>.</summary>
    /// <param name="key">Network id (or a reserved key for the local player).</param>
    /// <param name="rig">The figure's rig.</param>
    /// <param name="velocity">World units a second.</param>
    /// <param name="animTime">Render clock in seconds.</param>
    public LocomotionSample Walk(ulong key, CompiledVectorRig rig, Vector2 velocity, float animTime)
    {
        ArgumentNullException.ThrowIfNull(rig);
        return rig.TryGetAnimation(Stride.WalkClip, out CompiledVectorAnimation? walk)
            ? _memory.Of(key, animTime).Stride.Advance(key, rig, walk, velocity.Length(), animTime)
            : new LocomotionSample(Stride.WalkClip, animTime, 0f);
    }

    /// <summary>Steps the springs of the Cape and Tail of <paramref name="key"/> (<see cref="BodySprings"/>).</summary>
    public RigPoseLayers Swing(
        ulong key, CompiledVectorRig rig, float forwardSpeed, float animTime, float blow = 0f, bool mirrored = false)
    {
        ArgumentNullException.ThrowIfNull(rig);
        return rig.CapeSpring.IsEnabled || rig.TailSpring.IsEnabled
            ? _memory.Of(key, animTime).Springs.Step(rig, forwardSpeed, animTime, blow, mirrored)
            : default;
    }

    /// <summary>Gets the clip <paramref name="key"/> showed before its current one and how long the current one has played.</summary>
    public (CompiledVectorAnimation? Before, float Since) Switched(ulong key, float animTime) => _memory.Switched(key, animTime);

    /// <summary>Forgets figures that left view.</summary>
    public void Prune(float animTime) => _memory.Prune(animTime);
}
