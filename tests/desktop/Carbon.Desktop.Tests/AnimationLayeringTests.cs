// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using FluentAssertions;
using Xunit;
using Carbon.Desktop.Rendering.VectorArt.Animation;
using Carbon.Desktop.Rendering.World;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Tests;

/// <summary>Animation layering model (ADR-062): clip cross-fade, and the layers composed over it.</summary>
public sealed class AnimationLayeringTests
{
    private const int Bones = (int)VectorBoneId.Count;

    internal static CompiledVectorAnimation ConstantClip(float bodyDx, bool loop, float? blendIn = null)
    {
        BonePose[] pose = new BonePose[Bones];
        for (int i = 0; i < Bones; i++)
        {
            pose[i] = BonePose.Identity;
        }

        pose[(int)VectorBoneId.Body] = new BonePose { Dx = bodyDx, ScaleX = 1f, ScaleY = 1f };
        return new CompiledVectorAnimation(1f, loop, [new CompiledKeyframe(0f, pose), new CompiledKeyframe(1f, pose)], blendInSeconds: blendIn);
    }

    internal static CompiledVectorRig Rig(params (string Name, CompiledVectorAnimation Clip)[] clips)
    {
        Dictionary<string, CompiledVectorAnimation> map = new(StringComparer.OrdinalIgnoreCase);
        foreach ((string name, CompiledVectorAnimation clip) in clips)
        {
            map[name] = clip;
        }

        return new CompiledVectorRig("test", "Test", string.Empty, 1, new ColorRgba(255, 255, 255, 255), 34f, 34f, 30f,
            Vector2.Zero, Vector2.Zero, Vector2.Zero, new Vector2[Bones], [], map);
    }

    private static float BlendedBodyDx(float fromDx, float toDx, float weight)
    {
        Span<BonePose> to = stackalloc BonePose[Bones];
        Span<BonePose> from = stackalloc BonePose[Bones];
        CompiledVectorRig.SampleClip(ConstantClip(toDx, true), 0.5f, true, to);
        CompiledVectorRig.SampleClip(ConstantClip(fromDx, true), 0.5f, true, from);
        CompiledVectorRig.BlendFrom(to, from, weight);
        return to[(int)VectorBoneId.Body].Dx;
    }

    [Fact]
    public void BlendFrom_WeightZeroAndOne_GivesThePureClips()
    {
        BlendedBodyDx(4f, 10f, 0f).Should().Be(10f, "weight 0 keeps the current clip");
        BlendedBodyDx(4f, 10f, 1f).Should().Be(4f, "weight 1 shows the previous clip");
    }

    [Fact]
    public void BlendFrom_IncreasingWeight_MovesMonotonicallyTowardThePreviousPose()
    {
        float last = BlendedBodyDx(4f, 10f, 0f);
        for (int i = 1; i <= 10; i++)
        {
            float next = BlendedBodyDx(4f, 10f, i / 10f);
            next.Should().BeLessThan(last, "more weight on the previous pose moves toward it");
            last = next;
        }
    }

    [Fact]
    public void FromWeight_OverTheBlendWindow_FallsFromOneToZero()
    {
        ActorAnimStateTracker.FromWeight(0f, 0.1f).Should().Be(1f);
        ActorAnimStateTracker.FromWeight(0.05f, 0.1f).Should().BeApproximately(0.5f, 1e-4f);
        ActorAnimStateTracker.FromWeight(0.1f, 0.1f).Should().Be(0f);
        ActorAnimStateTracker.FromWeight(0.01f, 0f).Should().Be(0f, "a zero window is a hard cut");
    }

    [Fact]
    public void Update_ClipSwitch_FadesThePreviousClipOutOverItsBlendIn()
    {
        CompiledVectorAnimation idle = ConstantClip(0f, true);
        CompiledVectorAnimation walk = ConstantClip(5f, true, blendIn: 0.2f);
        CompiledVectorRig rig = Rig(("idle", idle), ("walk", walk));
        ActorAnimStateTracker tracker = new();

        tracker.Update(1UL, rig, "idle", 0.3f, false, 0f).HasCrossFade.Should().BeFalse("the first frame has nothing to fade from");
        tracker.Update(1UL, rig, "idle", 0.4f, false, 0.1f).HasCrossFade.Should().BeFalse("the clip did not change");

        RigPoseLayers atSwitch = tracker.Update(1UL, rig, "walk", 0.5f, false, 1f);
        atSwitch.FromClip.Should().BeSameAs(idle);
        atSwitch.FromWeight.Should().Be(1f);
        atSwitch.FromTime.Should().Be(0.4f, "the previous clip holds the pose it was showing");

        tracker.Update(1UL, rig, "walk", 0.6f, false, 1.1f).FromWeight.Should().BeApproximately(0.5f, 1e-4f);
        tracker.Update(1UL, rig, "walk", 0.7f, false, 1.2f).HasCrossFade.Should().BeFalse("walk's 0.2 s blend-in is over");
    }

    [Fact]
    public void Update_AttackCutBeforeItsActiveEnd_SnapsToTheNextClip()
    {
        CompiledVectorAnimation attack = ConstantClip(3f, false);
        CompiledVectorRig rig = Rig(("idle", ConstantClip(0f, true)), ("attack", attack), ("cast", ConstantClip(6f, false)));
        ActorAnimStateTracker tracker = new();

        _ = tracker.Update(7UL, rig, "attack", 0.2f, true, 0f);
        tracker.Update(7UL, rig, "cast", 0.0f, true, 0.01f).HasCrossFade.Should().BeFalse("the attack was cut during its wind-up");

        _ = tracker.Update(8UL, rig, "attack", 0.95f, true, 0f);
        tracker.Update(8UL, rig, "idle", 0.5f, false, 0.01f).HasCrossFade.Should().BeTrue("a finished attack settles into idle");
    }

    [Fact]
    public void Update_SameOneShotRestarted_CrossFadesFromTheLastPose()
    {
        CompiledVectorAnimation attack = ConstantClip(3f, false);
        CompiledVectorRig rig = Rig(("idle", ConstantClip(0f, true)), ("attack", attack));
        ActorAnimStateTracker tracker = new();

        _ = tracker.Update(1UL, rig, "attack", 0.9f, true, 0f);
        RigPoseLayers next = tracker.Update(1UL, rig, "attack", 0.05f, true, 0.01f);
        next.FromClip.Should().BeSameAs(attack, "the next combo swing on the same clip starts from the last swing's end pose");
    }

    [Fact]
    public void Prune_ActorNotSeen_IsDropped()
    {
        CompiledVectorRig rig = Rig(("idle", ConstantClip(0f, true)));
        ActorAnimStateTracker tracker = new();
        _ = tracker.Update(1UL, rig, "idle", 0f, false, 0f);
        tracker.Prune(2f);
        tracker.Count.Should().Be(1);
        tracker.Prune(10f);
        tracker.Count.Should().Be(0);
    }
}
