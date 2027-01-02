// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.World;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.App.Rendering.World.Actors.Clouds;
using Carbon.App.Rendering.World.Actors.Poses;
using Carbon.App.VectorArt.Animation;
using Carbon.App.VectorArt.Compiled.Rigs;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Definitions;
using Carbon.Graphics.Animation.Directions;

namespace Carbon.App.Rendering.World.Actors.Motion;

/// <summary>
/// How a figure moves, asked by the hero, the others, the mounts and the pose a dead one falls from: the clip and its
/// time, and the layers over it. It decides from what it is told and from what <see cref="FigureMemory"/> kept.
/// </summary>
internal sealed class FigureAnimator
{
    private readonly FigureMemory _memory = new();
    private readonly PatrolPaces _paces = new();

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

    /// <summary>Gets the direction <paramref name="key"/> is drawn facing (<see cref="Turning"/>).</summary>
    /// <param name="key">The figure.</param>
    /// <param name="heading">Where it faces.</param>
    /// <param name="atOnce">Whether it strikes, winds up, works or is hit.</param>
    /// <param name="reduceMotion">Whether motion is reduced.</param>
    /// <param name="animTime">Render clock in seconds.</param>
    public Direction8 Face(ulong key, Vector2 heading, bool atOnce, bool reduceMotion, float animTime) =>
        _memory.Of(key, animTime).Turning.Face(heading, atOnce, reduceMotion, animTime);

    /// <summary>
    /// Gets the direction another figure is drawn facing: at once while it strikes, winds up, works or is hit. Its work
    /// is told as its attack animation.
    /// </summary>
    public Direction8 Face(in RemoteEntityView figure, bool reduceMotion, float animTime) => this.Face(
        figure.NetworkId,
        ActorClipResolver.Facing(in figure),
        figure.AttackAnimRemaining > 0f || figure.Attack.IsActive || figure.HitFlashRemaining > 0f,
        reduceMotion,
        animTime);

    /// <summary>
    /// Gets what is drawn of a figure this frame: the one place where its clip, its time and every layer are put
    /// together.
    /// </summary>
    public FigureFrame Pose(in FigureMoment moment)
    {
        // A flyer stands on its cloud (ADR-078): it never walks, whoever chose the clip.
        string chosen = moment.Flying && moment.Clip == Stride.WalkClip ? ActorClipResolver.IdleClip : moment.Clip;
        (string clip, float time, bool normalized) = (chosen, moment.Time, moment.Normalized);
        ref FigureRecord felt = ref _memory.Of(moment.Key, moment.AnimTime);
        Struck struck = felt.Hit.Step(moment.HitFlash, moment.BlowAway, moment.Facing, moment.BlowShare, moment.AnimTime);
        Feeling feeling = moment.Seen is { } seen
            ? felt.Mood.Step(in seen, moment.Velocity, moment.Gait.Pace, moment.AnimTime)
            : Feeling.None;
        bool idle = !normalized && clip == ActorClipResolver.IdleClip;
        if (idle && moment.Breathes)
        {
            time = Waiting.Breath(moment.Key, moment.AnimTime) + feeling.Breathed;
        }

        if (!normalized && moment.HoldsStill)
        {
            time = WorldActorRenderer.IdleTime(moment.Feel, clip, time);
        }

        (float runLean, float legSwing) = (0f, 1f);
        if (!normalized && clip == Stride.WalkClip)
        {
            LocomotionSample stride = this.Walk(moment.Key, moment.Rig, moment.Velocity, moment.AnimTime, moment.Gait);
            (clip, time, runLean, legSwing) = (stride.Clip, stride.Time, stride.RunLean, stride.LegSwing);
        }

        clip = moment.Held ?? clip;
        RigPoseLayers bearing = this.Bear(new Stance(moment.Key, moment.Rig, moment.Velocity, moment.AnimTime)
        {
            OnFoot = moment.OnFoot,
            Idle = idle && moment.MayWait && moment.HitFlash <= 0f && moment.Held is null && !ActorGait.IsDrawnWalking(moment.Velocity)
                && moment.Posture.Act != PetAct.Glad && feeling is { Weary: <= 0f, Notice: < 0f, GiveUp: < 0f, Low: <= 0f },
            Hero = moment.Hero,
            ReduceMotion = moment.Feel.ReduceMotion,
            Low = moment.Low,
        });
        float forward = moment.Down ? 0f : ActorMotion.ForwardSpeed(moment.Velocity, moment.Facing);
        RigPoseLayers springs = this.Swing(moment.Key, moment.Rig, forward, moment.AnimTime, moment.Blow, moment.Mirrored);
        RigPoseLayers layers = this.Show(moment.Key, moment.Rig, clip, time, normalized, moment.AnimTime) with
        {
            RunLean = runLean,
            LegSwing = legSwing,
            SinkPixels = bearing.SinkPixels + moment.KneeSink,
            LeanRadians = bearing.LeanRadians + (moment.Flying && !moment.Down
                ? Math.Clamp(moment.Velocity.X / FlightCloudLook.FullStretchAt, -1f, 1f) * FlightCloudLook.LeanRadians
                : 0f),
            Act = bearing.Act,
            CapeRadians = springs.CapeRadians + Flutter(in moment),
            TailRadians = springs.TailRadians + Flutter(in moment),
            LegsClip = moment.Flying ? null : moment.LegsClip,
            LegsTime = moment.LegsTime,
            Upright = moment.Upright,
        };
        FigureFrame frame = new(clip, time, normalized, ActorMotion.WithHit(layers, moment.HitFlash, moment.Down));
        return Reactions.Onto(in frame, in moment, in feeling, in struck);
    }

    // Cape and tail flutter in the wind of a flight.
    private static float Flutter(in FigureMoment moment) =>
        moment.Flying && !moment.Down && !moment.Feel.ReduceMotion
            ? MathF.Sin(moment.AnimTime * FlightCloudLook.FlutterRadiansPerSecond) * FlightCloudLook.FlutterRadians
                * Math.Min(1f, moment.Velocity.Length() / FlightCloudLook.FullStretchAt)
            : 0f;

    /// <summary>Gets the gait of a monster or pet drawn <paramref name="drawnHeight"/> tall.</summary>
    public Gait GaitOf(MonsterCatalog catalog, ushort archetype, float drawnHeight) => new(drawnHeight, _paces.Of(catalog, archetype));

    /// <summary>Gets the gait of an entity drawn with <paramref name="rig"/>; only a monster or a pet has a pace of its own.</summary>
    public Gait GaitOf(MonsterCatalog catalog, in RemoteEntityView figure, CompiledVectorRig rig) =>
        figure.Kind is EntityKind.Monster or EntityKind.Pet
            ? this.GaitOf(catalog, figure.ArchetypeId, ActorClipResolver.DrawnHeight(rig, in figure))
            : default;

    /// <summary>
    /// Gets the layers of the weight of a figure's steps and of what it does while it waits; only these are set.
    /// </summary>
    public RigPoseLayers Bear(in Stance stance)
    {
        if (stance.Rig.Build is not { } build)
        {
            return default;
        }

        ref FigureRecord record = ref _memory.Of(stance.Key, stance.AnimTime);
        (float sink, float lean) = (0f, 0f);
        if (stance.OnFoot && !stance.ReduceMotion)
        {
            BodyWeightProfile weight = build.Weight;
            (sink, lean) = record.Weight.Step(stance.Velocity, ActorGait.IsDrawnWalking(stance.Velocity), in weight, stance.AnimTime);
        }
        else
        {
            record.Weight.Reset();
        }

        bool waits = stance.Idle && stance.OnFoot && !stance.ReduceMotion && !stance.Low;
        (CompiledVectorAnimation? act, float progress, float share) = record.Waiting.Step(
            stance.Key, waits, stance.Hero ? Waiting.HeroWaitSeconds : Waiting.WaitSeconds, build.Acts, stance.AnimTime);
        return new RigPoseLayers
        {
            SinkPixels = sink,
            LeanRadians = lean,
            Act = new PoseGesture(act, progress, share),
        };
    }

    /// <summary>Advances the stride of <paramref name="key"/> by the distance it moved and picks <c>walk</c> or <c>run</c>.</summary>
    /// <param name="key">Network id (or a reserved key for the local player).</param>
    /// <param name="rig">The figure's rig.</param>
    /// <param name="velocity">World units a second.</param>
    /// <param name="animTime">Render clock in seconds.</param>
    /// <param name="gait">What the steps and the run are measured against.</param>
    public LocomotionSample Walk(ulong key, CompiledVectorRig rig, Vector2 velocity, float animTime, in Gait gait = default)
    {
        ArgumentNullException.ThrowIfNull(rig);
        return rig.TryGetAnimation(Stride.WalkClip, out CompiledVectorAnimation? walk)
            ? _memory.Of(key, animTime).Stride.Advance(key, rig, walk, velocity.Length(), animTime, in gait)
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
