// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Characters;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class FaceExpressionTests
{
    [Fact]
    public void Of_TheSameInput_GivesTheSameFace()
    {
        for (int i = 0; i < 2000; i++)
        {
            float time = i * 0.017f;
            FaceExpression.Of("idle", 0f, time, 42).Should().Be(FaceExpression.Of("idle", 0f, time, 42));
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    [InlineData(99991)]
    public void Of_Idle_BlinksEveryTwoAndAHalfToFiveAndAHalfSeconds(int seed)
    {
        List<float> starts = [];
        for (int slot = 0; slot < 200; slot++)
        {
            starts.Add(FaceExpression.BlinkStart(slot, seed));
        }

        for (int i = 1; i < starts.Count; i++)
        {
            (starts[i] - starts[i - 1]).Should().BeInRange(2.4f, 5.5f);
        }
    }

    [Fact]
    public void Of_ABlink_IsHalfShutForThirtyMillisecondsOnEachSideOfSixtyShut()
    {
        float start = FaceExpression.BlinkStart(3, 5);
        EyesAt(start - 0.002f).Should().Be(EyeState.Open);
        EyesAt(start + 0.015f).Should().Be(EyeState.Half);
        EyesAt(start + 0.035f).Should().Be(EyeState.Closed);
        EyesAt(start + 0.085f).Should().Be(EyeState.Closed);
        EyesAt(start + 0.105f).Should().Be(EyeState.Half);
        EyesAt(start + 0.125f).Should().Be(EyeState.Open);

        static EyeState EyesAt(float time) => FaceExpression.Of("idle", 0f, time, 5).Eyes;
    }

    [Theory]
    [InlineData("downed")]
    [InlineData("sleep")]
    public void Of_LyingClips_KeepTheEyesShut(string clip) =>
        FaceExpression.Of(clip, 0f, 1f, 1).Eyes.Should().Be(EyeState.Closed);

    [Fact]
    public void Of_JustHit_WincesForTheWholeHitWindow()
    {
        FaceExpression.Of("idle", MonsterHurtPose.HitWindowSeconds - 0.15f, 1f, 1)
            .Should().Be(new FaceExpression(EyeState.Squint, MouthState.Hurt), "150 ms after the hit");
        FaceExpression.Of("idle", 0f, 1f, 1).Mouth.Should().Be(MouthState.Rest);
    }

    [Fact]
    public void Of_Eating_ChewsInTheBiteRhythm()
    {
        FaceExpression.Of("eat", 0f, 0.1f, 1).Mouth.Should().Be(MouthState.ChewOpen);
        FaceExpression.Of("eat", 0f, 0.4f, 1).Mouth.Should().Be(MouthState.ChewShut);
        FaceExpression.Of("eat", 0f, 0.66f, 1).Mouth.Should().Be(MouthState.ChewOpen, "a bite lasts 560 ms");
    }

    [Fact]
    public void Of_AStillPicture_HasItsEyesOpen() =>
        FaceExpression.Of("idle", 0f, 0f, 123).Eyes.Should().Be(EyeState.Open);
}
