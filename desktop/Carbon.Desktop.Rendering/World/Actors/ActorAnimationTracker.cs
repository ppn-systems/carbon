// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.VectorArt.Animation;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>
/// Client-only per-actor animation state (ADR-063): remembers each actor's last clip so a clip switch cross-fades from the
/// previous pose over the new clip's <see cref="CompiledVectorAnimation.BlendInSeconds"/>, and advances each actor's walk
/// phase by the distance it moved (<see cref="Locomote"/>), so feet do not slide at any speed. State lives in a dictionary of
/// structs keyed by network id, so steady-state frames do not allocate; actors not seen for a while are pruned.
/// </summary>
internal sealed class ActorAnimationTracker
{
    private const float StaleTimeoutSeconds = 4f;
    private const float PruneIntervalSeconds = 1f;
    private const float SeenSeconds = 0.5f;

    // A normalized clip that jumps back by more than this restarted (the next swing of a combo on the same clip).
    private const float RestartThreshold = 0.5f;

    /// <summary>Stride per walk loop, in rig world heights, for a walk clip without <c>strideLength</c>.</summary>
    internal const float FallbackStrideHeights = 2.5f;

    /// <summary>Speed, as a multiple of the walk clip's own speed, above which a rig runs.</summary>
    internal const float RunStrideRatio = 1.3f;

    // Speed share above RunStrideRatio over which the procedural lean reaches full strength.
    private const float RunLeanRamp = 0.4f;

    // Exponential smoothing rate of the speed (per second); remote velocities are estimated and noisy.
    private const float MotionSmoothingRate = 12f;

    private const string WalkClip = "walk";
    private const string RunClip = "run";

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
        public bool HasLocomotion;
        public float Phase;
        public float SmoothedSpeed;
        public float LocomotionTime;
        public bool HasSecondary;
        public float SecondaryTime;
        public SecondaryMotion.SpringState Cape;
        public SecondaryMotion.SpringState Tail;

        // The wind's push on the cape, toward the east of the screen whichever way the actor looks.
        public SecondaryMotion.SpringState Blown;
        public CompiledVectorAnimation? Before;
        public uint Mount;
        public float MountSeen;
        public bool HasMount;
        public float Flight;
    }

    private readonly Dictionary<ulong, ActorAnimState> _states = new(64);
    private float _nextPruneTime;

    /// <summary>Gets or sets this frame's wind, for the capes.</summary>
    public WindField Wind { get; set; }

    /// <summary>Gets the number of tracked actors.</summary>
    internal int Count => _states.Count;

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
            state.Rig = rig;
            state.Clip = clip;
            state.Time = time;
            state.IsNormalized = isNormalized;
            state.FromClip = null;
            state.Before = null;
            state.SwitchTime = animTime;
            state.LastSeen = animTime;
            return default;
        }

        bool restarted = isNormalized && state.IsNormalized && ReferenceEquals(state.Clip, clip) && time < state.Time - RestartThreshold;
        if (!ReferenceEquals(state.Clip, clip) || restarted)
        {
            state.Before = state.Clip;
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

    /// <summary>
    /// Advances <paramref name="actorKey"/>'s stride phase by the distance it moved since its last sample and picks
    /// <c>run</c> over <c>walk</c> when it moves faster than <see cref="RunStrideRatio"/> times the walk clip's speed.
    /// </summary>
    /// <param name="actorKey">Network id (or a reserved key for the local player).</param>
    /// <param name="rig">Actor rig.</param>
    /// <param name="velocity">Actor velocity in world units per second.</param>
    /// <param name="animTime">Render clock in seconds.</param>
    /// <returns>The locomotion clip and its time.</returns>
    public LocomotionSample Locomote(ulong actorKey, CompiledVectorRig rig, Vector2 velocity, float animTime)
    {
        ArgumentNullException.ThrowIfNull(rig);
        if (!rig.TryGetAnimation(WalkClip, out CompiledVectorAnimation? walk))
        {
            return new LocomotionSample(WalkClip, animTime, 0f);
        }

        float speed = velocity.Length();
        ref ActorAnimState state = ref CollectionsMarshal.GetValueRefOrAddDefault(_states, actorKey, out _);
        if (!state.HasLocomotion)
        {
            state.HasLocomotion = true;
            state.Phase = actorKey % 7 * 0.13f % 1f; // neighbours do not step in lockstep
            state.SmoothedSpeed = speed;
            state.LocomotionTime = animTime;
        }

        float dt = Math.Clamp(animTime - state.LocomotionTime, 0f, 0.1f);
        state.LocomotionTime = animTime;
        state.LastSeen = animTime;
        state.SmoothedSpeed += (speed - state.SmoothedSpeed) * MathF.Min(1f, dt * MotionSmoothingRate);

        float walkSpeed = StrideOf(walk, rig) / walk.Duration;
        bool fast = state.SmoothedSpeed > walkSpeed * RunStrideRatio;
        CompiledVectorAnimation clip = walk;
        string clipName = WalkClip;
        if (fast && rig.TryGetAnimation(RunClip, out CompiledVectorAnimation? run))
        {
            clip = run;
            clipName = RunClip;
        }

        state.Phase = AdvancePhase(state.Phase, state.SmoothedSpeed * dt, StrideOf(clip, rig));
        float lean = fast && clip == walk
            ? Math.Clamp(((state.SmoothedSpeed / walkSpeed) - RunStrideRatio) / RunLeanRamp, 0f, 1f)
            : 0f;
        return new LocomotionSample(clipName, state.Phase * clip.Duration, lean);
    }

    /// <summary>
    /// Gets the clip <paramref name="actorKey"/> showed before its current one and how long the current one has played.
    /// </summary>
    /// <param name="actorKey">The actor's key.</param>
    /// <param name="animTime">Render clock in seconds.</param>
    /// <returns>The earlier clip (none for a newly seen actor) and the seconds since the switch.</returns>
    public (CompiledVectorAnimation? Before, float Since) Switched(ulong actorKey, float animTime) =>
        _states.TryGetValue(actorKey, out ActorAnimState state) && state.Clip is not null
            ? (state.Before, animTime - state.SwitchTime)
            : (null, 0f);

    /// <summary>Notes how clear of the ground the animal of <paramref name="actorKey"/> is this frame, 0 to 1.</summary>
    public void NoteFlight(ulong actorKey, float share) => CollectionsMarshal.GetValueRefOrAddDefault(_states, actorKey, out _).Flight = share;

    /// <summary>Gets the share noted by <see cref="NoteFlight"/> last, 0 for an actor never noted.</summary>
    public float Flight(ulong actorKey) => _states.TryGetValue(actorKey, out ActorAnimState state) ? state.Flight : 0f;

    /// <summary>Notes which mount item <paramref name="actorKey"/> rides this frame and returns the one noted before.</summary>
    /// <param name="actorKey">The rider's key.</param>
    /// <param name="mount">The mount item, 0 on foot.</param>
    /// <param name="animTime">Render clock in seconds.</param>
    /// <param name="seen">Whether the rider was on screen a moment ago, so a difference is a change that happened.</param>
    public uint ObserveMount(ulong actorKey, uint mount, float animTime, out bool seen)
    {
        ref ActorAnimState state = ref CollectionsMarshal.GetValueRefOrAddDefault(_states, actorKey, out _);
        uint before = state.Mount;
        seen = state.HasMount && animTime - state.MountSeen < SeenSeconds;
        state.HasMount = true;
        state.Mount = mount;
        state.MountSeen = animTime;
        state.LastSeen = animTime;
        return before;
    }

    /// <summary>
    /// Steps <paramref name="actorKey"/>'s Cape and Tail springs (<see cref="SecondaryMotion"/>) toward the lag for its
    /// forward speed. The springs start at rest on the first sample, so a newly seen actor does not swing. The wind pushes
    /// the cape through a spring of its own with the cape's stiffness, kept in screen terms so that turning round does not
    /// swing it to the west.
    /// </summary>
    /// <param name="actorKey">Network id (or a reserved key for the local player).</param>
    /// <param name="rig">Actor rig.</param>
    /// <param name="forwardSpeed">Speed along the facing, world units per second.</param>
    /// <param name="animTime">Render clock in seconds.</param>
    /// <param name="blow">The wind's push on the cape toward the east, radians.</param>
    /// <param name="mirrored">Whether the figure is drawn mirrored, looking west.</param>
    /// <returns>The layers with only the Cape and Tail offsets set.</returns>
    public RigPoseLayers StepSecondary(
        ulong actorKey, CompiledVectorRig rig, float forwardSpeed, float animTime, float blow = 0f, bool mirrored = false)
    {
        ArgumentNullException.ThrowIfNull(rig);
        SecondaryMotionConfig cape = rig.CapeSpring;
        SecondaryMotionConfig tail = rig.TailSpring;
        if (!cape.IsEnabled && !tail.IsEnabled)
        {
            return default;
        }

        float capeTarget = SecondaryMotion.Target(in cape, forwardSpeed);
        float tailTarget = SecondaryMotion.Target(in tail, forwardSpeed);
        ref ActorAnimState state = ref CollectionsMarshal.GetValueRefOrAddDefault(_states, actorKey, out _);
        if (!state.HasSecondary)
        {
            state.HasSecondary = true;
            state.SecondaryTime = animTime;
            state.Cape = new SecondaryMotion.SpringState { Angle = capeTarget };
            state.Tail = new SecondaryMotion.SpringState { Angle = tailTarget };
            state.Blown = new SecondaryMotion.SpringState { Angle = blow };
        }

        float dt = animTime - state.SecondaryTime;
        state.SecondaryTime = animTime;
        state.LastSeen = animTime;
        if (cape.IsEnabled)
        {
            SecondaryMotion.Step(ref state.Cape, in cape, capeTarget, dt);
            SecondaryMotion.Step(ref state.Blown, in cape, blow, dt);
        }

        if (tail.IsEnabled)
        {
            SecondaryMotion.Step(ref state.Tail, in tail, tailTarget, dt);
        }

        return new RigPoseLayers
        {
            // A positive turn swings a hem to the figure's left: east on screen only where the figure is mirrored.
            CapeRadians = cape.IsEnabled ? state.Cape.Angle + (mirrored ? state.Blown.Angle : -state.Blown.Angle) : 0f,
            TailRadians = tail.IsEnabled ? state.Tail.Angle : 0f,
        };
    }

    /// <summary>Advances a stride phase <c>[0..1)</c> by <paramref name="distance"/> over <paramref name="stride"/>.</summary>
    /// <param name="phase">Current phase.</param>
    /// <param name="distance">World units moved.</param>
    /// <param name="stride">World units per loop.</param>
    /// <returns>The new phase.</returns>
    internal static float AdvancePhase(float phase, float distance, float stride)
    {
        float next = phase + (distance / MathF.Max(1f, stride));
        return next - MathF.Floor(next);
    }

    /// <summary>Gets the clip's stride, or <see cref="FallbackStrideHeights"/> rig heights when the clip sets none.</summary>
    /// <param name="clip">Locomotion clip.</param>
    /// <param name="rig">Rig.</param>
    /// <returns>World units per loop.</returns>
    internal static float StrideOf(CompiledVectorAnimation clip, CompiledVectorRig rig) =>
        clip.StrideLength > 0f ? clip.StrideLength : rig.WorldHeight * FallbackStrideHeights;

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
