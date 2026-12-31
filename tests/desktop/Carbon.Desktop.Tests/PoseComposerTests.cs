// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Animation.Motion;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Characters;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The sources a draw's bones are composed from, told by the bones alone (prompt 322).</summary>
public sealed class PoseComposerTests
{
    private const int Count = (int)VectorBoneId.Count;

    private static readonly CompiledVectorRig s_hero = HeroArt.Rig("base_hero.cvg.json");

    [Fact]
    public void Compose_NoLayers_IsTheClip()
    {
        Span<BonePose> clip = stackalloc BonePose[Count];
        s_hero.EvaluatePose("walk", "idle", 0.2f, isNormalized: false, clip);

        Compose(Moment("walk", 0.2f)).Should().Equal(clip.ToArray());
    }

    [Fact]
    public void Compose_CrossFadeAtFullWeight_IsTheClipBefore()
    {
        _ = s_hero.TryGetAnimation("walk", out CompiledVectorAnimation? walk);
        RigPoseLayers layers = new() { FromClip = walk, FromTime = 0.2f, FromWeight = 1f };

        Compose(Moment("idle", 0f) with { Layers = layers }).Should().Equal(Compose(Moment("walk", 0.2f)));
    }

    [Fact]
    public void Compose_BusyHands_TakesOnlyTheLegsFromTheLegsClip()
    {
        _ = s_hero.TryGetAnimation("walk", out CompiledVectorAnimation? walk);
        BonePose[] still = Compose(Moment("idle", 0f));
        BonePose[] walking = Compose(Moment("walk", 0.2f));

        BonePose[] busy = Compose(Moment("idle", 0f) with { Layers = new RigPoseLayers { LegsClip = walk, LegsTime = 0.2f } });

        busy[(int)VectorBoneId.LegLeft].Should().Be(walking[(int)VectorBoneId.LegLeft]).And.NotBe(still[(int)VectorBoneId.LegLeft]);
        busy[(int)VectorBoneId.ArmFront].Should().Be(still[(int)VectorBoneId.ArmFront]);
    }

    [Fact]
    public void Compose_Upright_KeepsTheTrunkOverItsPlaceAndLeavesTheBackArm()
    {
        BonePose[] walking = Compose(Moment("attack", 0.3f));

        BonePose[] upright = Compose(Moment("attack", 0.3f) with { Layers = new RigPoseLayers { Upright = true } });

        upright[(int)VectorBoneId.Body].RotRad.Should().Be(0f);
        upright[(int)VectorBoneId.Head].Dx.Should().Be(0f);
        upright[(int)VectorBoneId.ArmBack].Should().Be(walking[(int)VectorBoneId.ArmBack]);
    }

    [Fact]
    public void Compose_Springs_TurnTheCapeAndTail()
    {
        BonePose[] still = Compose(Moment("idle", 0f));

        BonePose[] swung = Compose(Moment("idle", 0f) with { Layers = new RigPoseLayers { CapeRadians = 0.2f, TailRadians = -0.3f } });

        swung[(int)VectorBoneId.Cape].RotRad.Should().Be(still[(int)VectorBoneId.Cape].RotRad + 0.2f);
        swung[(int)VectorBoneId.Tail].RotRad.Should().Be(still[(int)VectorBoneId.Tail].RotRad - 0.3f);
    }

    [Fact]
    public void Compose_HurtAndJump_MoveTheBody()
    {
        BonePose[] still = Compose(Moment("idle", 0f));

        BonePose[] hurt = Compose(Moment("idle", 0f) with { Layers = new RigPoseLayers { Hurt = new PoseGesture(s_hero.Build!.Gestures.HurtFront, 0f) } });
        BonePose[] jumping = Compose(Moment("idle", 0f) with { Jump = new JumpVisualState(0.6f, 0.5f, 0f, false) });

        hurt.Should().NotEqual(still);
        jumping.Should().NotEqual(still);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Compose_RunLean_TiltsOnlyAProfile(bool profile)
    {
        RigView view = profile ? RigView.Side : RigView.Front;

        BonePose[] bones = Compose(Moment("walk", 0f, view) with { Layers = new RigPoseLayers { RunLean = 1f } });

        foreach (BonePose bone in bones)
        {
            bool leans = bone.TiltRadians != 0f;
            leans.Should().Be(profile);
        }
    }

    [Fact]
    public void Compose_Tilt_TiltsEveryBone() =>
        Compose(Moment("idle", 0f, RigView.Front) with { Tilt = 0.25f }).Should().OnlyContain(bone => bone.TiltRadians == 0.25f);

    private static PoseMoment Moment(string clip, float time, RigView view = RigView.Side) =>
        new(clip, time, IsNormalized: false, view, Mirrored: false);

    private static BonePose[] Compose(PoseMoment moment)
    {
        BonePose[] bones = new BonePose[Count];
        PoseComposer.Compose(s_hero, in moment, bones);
        return bones;
    }
}
