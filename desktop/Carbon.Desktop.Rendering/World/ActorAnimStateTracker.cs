// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Carbon.Desktop.Rendering.VectorArt.Animation;

namespace Carbon.Desktop.Rendering.World;

/// <summary>
/// Client-only per-actor animation state (ADR-062): remembers each actor's last clip so a clip switch cross-fades from the
/// previous pose over the new clip's <see cref="CompiledVectorAnimation.BlendInSeconds"/>. State lives in a dictionary of
/// structs keyed by network id, so steady-state frames do not allocate; actors not seen for a while are pruned.
/// </summary>
internal sealed class ActorAnimStateTracker
{
    private const float StaleTimeoutSeconds = 4f;
    private const float PruneIntervalSeconds = 1f;

    // A normalized clip that jumps back by more than this restarted (the next swing of a combo on the same clip).
    private const float RestartThreshold = 0.5f;

    private struct ActorAnimState
    {
        public CompiledVectorRig? Rig;
        public CompiledVectorAnimation? Clip;
        public float Time;
        public bool IsNormalized;
        public CompiledVectorAnimation? FromClip;
        public float FromTime;
        public bool FromIsNormalized;
        public float SwitchTime;
        public float BlendSeconds;
        public float LastSeen;
    }

    private readonly Dictionary<ulong, ActorAnimState> _states = new(64);
    private float _nextPruneTime;

    /// <summary>Gets the number of tracked actors.</summary>
    public int Count => _states.Count;

    /// <summary>
    /// Records the clip <paramref name="actorKey"/> shows this frame and returns the layers to draw it with.
    /// </summary>
    /// <param name="actorKey">Network id (or a reserved key for the local player).</param>
    /// <param name="rig">Actor rig.</param>
    /// <param name="clipName">Clip shown this frame (falls back to <c>idle</c> like the renderer).</param>
    /// <param name="time">Clip time in seconds, or normalized progress.</param>
    /// <param name="isNormalized">Whether <paramref name="time"/> is normalized.</param>
    /// <param name="animTime">Render clock in seconds.</param>
    /// <returns>The cross-fade layer (default when nothing fades).</returns>
    public RigPoseLayers Update(ulong actorKey, CompiledVectorRig rig, string clipName, float time, bool isNormalized, float animTime)
    {
        ArgumentNullException.ThrowIfNull(rig);
        _ = rig.TryResolveClip(clipName, "idle", out CompiledVectorAnimation? clip);
        ref ActorAnimState state = ref CollectionsMarshal.GetValueRefOrAddDefault(_states, actorKey, out bool existed);
        if (!existed || !ReferenceEquals(state.Rig, rig))
        {
            state = new ActorAnimState { Rig = rig, Clip = clip, Time = time, IsNormalized = isNormalized, LastSeen = animTime };
            return default;
        }

        bool restarted = isNormalized && state.IsNormalized && ReferenceEquals(state.Clip, clip) && time < state.Time - RestartThreshold;
        if (!ReferenceEquals(state.Clip, clip) || restarted)
        {
            state.FromClip = state.Clip;
            state.FromTime = state.Time;
            state.FromIsNormalized = state.IsNormalized;
            state.SwitchTime = animTime;
            state.BlendSeconds = clip is null || IsInterruptedAttack(state.Clip, state.Time, state.IsNormalized) ? 0f : clip.BlendInSeconds;
            state.Clip = clip;
        }

        state.Time = time;
        state.IsNormalized = isNormalized;
        state.LastSeen = animTime;
        float weight = FromWeight(animTime - state.SwitchTime, state.BlendSeconds);
        if (weight <= 0f || state.FromClip is null)
        {
            state.FromClip = null;
            return default;
        }

        return new RigPoseLayers
        {
            FromClip = state.FromClip,
            FromTime = state.FromTime,
            FromIsNormalized = state.FromIsNormalized,
            FromWeight = weight,
        };
    }

    /// <summary>Drops actors not drawn for <see cref="StaleTimeoutSeconds"/> (left the area of interest).</summary>
    /// <param name="animTime">Render clock in seconds.</param>
    public void Prune(float animTime)
    {
        if (animTime < _nextPruneTime)
        {
            return;
        }

        _nextPruneTime = animTime + PruneIntervalSeconds;
        foreach (KeyValuePair<ulong, ActorAnimState> entry in _states)
        {
            if (animTime - entry.Value.LastSeen > StaleTimeoutSeconds)
            {
                _ = _states.Remove(entry.Key);
            }
        }
    }

    /// <summary>
    /// Weight of the previous pose <paramref name="elapsed"/> seconds after a switch: 1 at the switch, eased to 0 at
    /// <paramref name="blendSeconds"/>; 0 when the switch does not blend.
    /// </summary>
    /// <param name="elapsed">Seconds since the switch.</param>
    /// <param name="blendSeconds">Blend window.</param>
    /// <returns>Weight <c>[0..1]</c>.</returns>
    internal static float FromWeight(float elapsed, float blendSeconds)
    {
        if (blendSeconds <= 0f || elapsed >= blendSeconds)
        {
            return 0f;
        }

        return 1f - KeyframeEasing.Apply(KeyframeEase.InOut, MathF.Max(0f, elapsed) / blendSeconds);
    }

    // An attack cut off before the end of its active window snaps to the next clip: the new swing's wind-up must start on
    // the server's beat, not under a fading strike.
    private static bool IsInterruptedAttack(CompiledVectorAnimation? clip, float time, bool isNormalized) =>
        clip is not null && !clip.Loop && isNormalized && time < clip.PhaseMarks.ActiveEnd;
}
